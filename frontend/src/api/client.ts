/**
 * API Client Layer for Adaptive Dashboard Research
 * Standardized HTTP client with in-memory Bearer token + HttpOnly Cookie credentials,
 * timeout, and unified 401/403 security handling.
 * Does NOT store JWT tokens in localStorage to mitigate XSS token theft.
 */

export interface ApiResponse<T> {
  data: T;
  status: number;
  message?: string;
}

export class ApiError extends Error {
  public statusCode: number;
  public details?: unknown;

  constructor(message: string, statusCode: number, details?: unknown) {
    super(message);
    this.name = 'ApiError';
    this.statusCode = statusCode;
    this.details = details;
  }
}

const BASE_URL = import.meta.env.VITE_API_BASE_URL || 'http://localhost:5000/api';
const DEFAULT_TIMEOUT = Number(import.meta.env.VITE_API_TIMEOUT) || 10000;

export const isMockMode = (): boolean => {
  return import.meta.env.VITE_USE_MOCK_API === 'true';
};

// In-memory token storage (isolated from window.localStorage / sessionStorage to prevent XSS theft)
let inMemoryAccessToken: string | null = null;
let inMemoryTokenExpiresAt: number | null = null;

// Clean up any legacy token left in localStorage from older versions
try {
  localStorage.removeItem('adaptive_dashboard_token');
} catch {
  // Ignore storage access errors
}

export const setInMemoryAuthToken = (token: string | null, expiresAtIso?: string | null): void => {
  inMemoryAccessToken = token;
  if (token && expiresAtIso) {
    const parsed = Date.parse(expiresAtIso);
    inMemoryTokenExpiresAt = Number.isNaN(parsed) ? null : parsed;
  } else {
    inMemoryTokenExpiresAt = null;
  }
};

export const getInMemoryAuthToken = (): string | null => {
  if (inMemoryAccessToken && inMemoryTokenExpiresAt && Date.now() >= inMemoryTokenExpiresAt) {
    inMemoryAccessToken = null;
    inMemoryTokenExpiresAt = null;
    window.dispatchEvent(new CustomEvent('auth:unauthorized', { detail: { reason: 'expired' } }));
    return null;
  }
  return inMemoryAccessToken;
};

class HttpClient {
  private baseUrl: string;

  constructor(baseUrl: string) {
    this.baseUrl = baseUrl.endsWith('/') ? baseUrl.slice(0, -1) : baseUrl;
  }

  private async request<T>(
    endpoint: string,
    options: RequestInit = {}
  ): Promise<T> {
    const url = `${this.baseUrl}${endpoint.startsWith('/') ? endpoint : `/${endpoint}`}`;
    const token = getInMemoryAuthToken();

    const headers: Record<string, string> = {
      'Content-Type': 'application/json',
      Accept: 'application/json',
      ...((options.headers as Record<string, string>) || {})
    };

    if (token) {
      headers['Authorization'] = `Bearer ${token}`;
    }

    const controller = new AbortController();
    const timeoutId = setTimeout(() => controller.abort(), DEFAULT_TIMEOUT);

    try {
      const response = await fetch(url, {
        ...options,
        headers,
        credentials: 'include', // Send & receive HttpOnly SameSite cookies
        signal: controller.signal
      });

      clearTimeout(timeoutId);

      if (!response.ok) {
        let errorDetails: { message?: string } | null = null;
        try {
          errorDetails = await response.json();
        } catch {
          // Non-JSON body
        }

        if (response.status === 401) {
          setInMemoryAuthToken(null);
          if (!endpoint.includes('/auth/login')) {
            window.dispatchEvent(new CustomEvent('auth:unauthorized', { detail: { reason: '401' } }));
          }
          throw new ApiError(
            errorDetails?.message || 'Phiên đăng nhập không hợp lệ hoặc đã hết hạn. Vui lòng đăng nhập lại.',
            401,
            errorDetails
          );
        }

        if (response.status === 403) {
          throw new ApiError(
            errorDetails?.message || 'Bạn không có quyền truy cập tài nguyên hoặc thực hiện thao tác này.',
            403,
            errorDetails
          );
        }

        if (response.status === 404) {
          throw new ApiError(
            errorDetails?.message || `Không tìm thấy tài nguyên yêu cầu: ${endpoint}`,
            404,
            errorDetails
          );
        }

        throw new ApiError(
          errorDetails?.message || `Lỗi máy chủ: HTTP ${response.status}`,
          response.status,
          errorDetails
        );
      }

      if (response.status === 204) {
        return {} as T;
      }

      return (await response.json()) as T;
    } catch (error: unknown) {
      clearTimeout(timeoutId);

      if (error instanceof ApiError) {
        throw error;
      }

      if (error instanceof DOMException && error.name === 'AbortError') {
        throw new ApiError('Yêu cầu kết nối tới máy chủ bị quá thời gian chờ (Timeout).', 408);
      }

      const msg = error instanceof Error ? error.message : 'Không thể kết nối tới máy chủ Backend API.';
      throw new ApiError(msg, 0);
    }
  }

  public get<T>(endpoint: string, params?: Record<string, string | number | boolean>): Promise<T> {
    let queryString = '';
    if (params) {
      const searchParams = new URLSearchParams();
      Object.entries(params).forEach(([key, value]) => {
        if (value !== undefined && value !== null) {
          searchParams.append(key, String(value));
        }
      });
      const qs = searchParams.toString();
      if (qs) queryString = `?${qs}`;
    }
    return this.request<T>(`${endpoint}${queryString}`, { method: 'GET' });
  }

  public post<T>(endpoint: string, body?: unknown): Promise<T> {
    return this.request<T>(endpoint, {
      method: 'POST',
      body: body !== undefined ? JSON.stringify(body) : undefined
    });
  }

  public put<T>(endpoint: string, body?: unknown): Promise<T> {
    return this.request<T>(endpoint, {
      method: 'PUT',
      body: body !== undefined ? JSON.stringify(body) : undefined
    });
  }

  public patch<T>(endpoint: string, body?: unknown): Promise<T> {
    return this.request<T>(endpoint, {
      method: 'PATCH',
      body: body !== undefined ? JSON.stringify(body) : undefined
    });
  }

  public delete<T>(endpoint: string): Promise<T> {
    return this.request<T>(endpoint, { method: 'DELETE' });
  }
}

export const apiClient = new HttpClient(BASE_URL);
