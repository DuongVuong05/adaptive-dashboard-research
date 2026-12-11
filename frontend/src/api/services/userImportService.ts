import { ApiError, getInMemoryAuthToken } from '../client';

export interface UserImportRowPreviewDto {
  rowNumber: number;
  userCode: string;
  fullName: string;
  email: string;
  role: string;
  normalizedRole?: string | null;
  classCode?: string | null;
  facultyCode?: string | null;
  participantCode?: string | null;
  isValid: boolean;
  status: string;
  errors: string[];
  warnings: string[];
}

export interface UserImportRowErrorDto {
  rowNumber: number;
  column: string;
  errorCode: string;
  message: string;
}

export interface UserImportPreviewResponseDto {
  success: boolean;
  message: string;
  fileHash: string;
  transactionPolicy: string;
  canConfirm: boolean;
  totalRows: number;
  validRows: number;
  invalidRows: number;
  existingAccountCount: number;
  duplicateEmailCount: number;
  duplicateUserCodeCount: number;
  duplicateParticipantCodeCount: number;
  invalidRoleCount: number;
  missingClassCodeCount: number;
  missingColumns: string[];
  rows: UserImportRowPreviewDto[];
  errors: UserImportRowErrorDto[];
}

export interface ImportedUserSummaryDto {
  userId: string;
  userCode: string;
  fullName: string;
  email: string;
  role: string;
  classCode?: string | null;
  facultyCode?: string | null;
  participantCode?: string | null;
  activationStatus: string;
}

export interface UserImportConfirmResponseDto {
  success: boolean;
  importId: string;
  message: string;
  transactionPolicy: string;
  activationNotice: string;
  importedAt: string;
  totalRows: number;
  createdCount: number;
  failedCount: number;
  createdUsers: ImportedUserSummaryDto[];
  errors: UserImportRowErrorDto[];
}

export interface UserImportHistoryDto {
  importId: string;
  importedAt: string;
  importedByUserId: string;
  fileName: string;
  fileHash: string;
  transactionPolicy: string;
  totalRows: number;
  createdCount: number;
  failedCount: number;
  createdUsers: ImportedUserSummaryDto[];
}

const BASE_URL = (import.meta.env.VITE_API_BASE_URL || 'http://localhost:5000/api').replace(/\/$/, '');

const getAuthHeaders = (): Record<string, string> => {
  const token = getInMemoryAuthToken();
  return token ? { Authorization: `Bearer ${token}` } : {};
};

export const userImportService = {
  async downloadTemplate(): Promise<void> {
    const response = await fetch(`${BASE_URL}/admin/users/import/template`, {
      method: 'GET',
      headers: {
        ...getAuthHeaders()
      },
      credentials: 'include'
    });

    if (!response.ok) {
      throw new ApiError('Không thể tải file mẫu Excel. Vui lòng kiểm tra quyền Quản trị viên (Admin).', response.status);
    }

    const blob = await response.blob();
    const url = window.URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = 'user_import_template.xlsx';
    document.body.appendChild(link);
    link.click();
    link.remove();
    window.URL.revokeObjectURL(url);
  },

  async previewImport(file: File): Promise<UserImportPreviewResponseDto> {
    const formData = new FormData();
    formData.append('file', file);

    const response = await fetch(`${BASE_URL}/admin/users/import/preview`, {
      method: 'POST',
      headers: {
        Accept: 'application/json',
        ...getAuthHeaders()
      },
      body: formData,
      credentials: 'include'
    });

    let body: any = null;
    try {
      body = await response.json();
    } catch {
      // Non-JSON response
    }

    if (!response.ok) {
      if (body && Array.isArray(body.rows)) {
        return body as UserImportPreviewResponseDto;
      }
      throw new ApiError(
        body?.message || `Lỗi kiểm tra file Excel (HTTP ${response.status}).`,
        response.status,
        body
      );
    }

    return body as UserImportPreviewResponseDto;
  },

  async confirmImport(file: File): Promise<UserImportConfirmResponseDto> {
    const formData = new FormData();
    formData.append('file', file);

    const response = await fetch(`${BASE_URL}/admin/users/import/confirm`, {
      method: 'POST',
      headers: {
        Accept: 'application/json',
        ...getAuthHeaders()
      },
      body: formData,
      credentials: 'include'
    });

    let body: any = null;
    try {
      body = await response.json();
    } catch {
      // Non-JSON response
    }

    if (!response.ok) {
      throw new ApiError(
        body?.message || `Lỗi xác nhận import tài khoản (HTTP ${response.status}).`,
        response.status,
        body
      );
    }

    return body as UserImportConfirmResponseDto;
  },

  async getImportHistoryById(importId: string): Promise<UserImportHistoryDto> {
    const response = await fetch(`${BASE_URL}/admin/users/import/history/${importId}`, {
      method: 'GET',
      headers: {
        Accept: 'application/json',
        ...getAuthHeaders()
      },
      credentials: 'include'
    });

    if (!response.ok) {
      throw new ApiError(`Không tìm thấy lịch sử phiên import (${response.status}).`, response.status);
    }

    return (await response.json()) as UserImportHistoryDto;
  }
};
