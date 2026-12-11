import React, { useState, useRef, DragEvent, ChangeEvent } from 'react';
import {
  UploadCloud,
  FileSpreadsheet,
  CheckCircle2,
  AlertTriangle,
  XCircle,
  Download,
  ShieldAlert,
  ShieldCheck,
  Loader2,
  RefreshCw,
  Info,
  Users
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import {
  userImportService,
  UserImportPreviewResponseDto,
  UserImportConfirmResponseDto,
  ApiError
} from '../api';

export const AdminUserImportView: React.FC = () => {
  const { user } = useAuth();
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [isDragging, setIsDragging] = useState(false);
  const [isPreviewLoading, setIsPreviewLoading] = useState(false);
  const [isConfirmLoading, setIsConfirmLoading] = useState(false);
  const [isTemplateLoading, setIsTemplateLoading] = useState(false);
  const [showConfirmModal, setShowConfirmModal] = useState(false);

  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [previewData, setPreviewData] = useState<UserImportPreviewResponseDto | null>(null);
  const [confirmResult, setConfirmResult] = useState<UserImportConfirmResponseDto | null>(null);

  const isAdmin = user?.activeRole === 'ADMIN' || user?.roles?.includes('ADMIN');

  if (!isAdmin) {
    return (
      <div className="ui-card" style={{ padding: '48px 24px', textAlign: 'center' }}>
        <ShieldAlert size={40} color="#dc2626" style={{ margin: '0 auto 12px' }} />
        <h2 style={{ fontSize: '18px', fontWeight: 800, color: 'var(--text-heading)' }}>
          Khu vực Quản trị Hệ thống (403 Forbidden)
        </h2>
        <p style={{ fontSize: '13px', color: 'var(--text-muted)', marginTop: '6px' }}>
          Chức năng Import danh sách người dùng từ Excel chỉ dành riêng cho Quản trị viên (Admin).
        </p>
      </div>
    );
  }

  const resetFileState = (file: File | null) => {
    setSelectedFile(file);
    setPreviewData(null);
    setConfirmResult(null);
    setErrorMessage(null);
    setShowConfirmModal(false);
  };

  const validateClientSideFile = (file: File): boolean => {
    if (!file.name.toLowerCase().endsWith('.xlsx')) {
      setErrorMessage('Định dạng file không hợp lệ. Vui lòng chỉ chọn file Excel chuẩn (.xlsx).');
      return false;
    }
    if (file.size === 0) {
      setErrorMessage('File Excel đang trống (0 bytes).');
      return false;
    }
    if (file.size > 5 * 1024 * 1024) {
      setErrorMessage('Dung lượng file vượt quá giới hạn tối đa 5MB.');
      return false;
    }
    return true;
  };

  const handleFileSelect = (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0] || null;
    if (file && validateClientSideFile(file)) {
      resetFileState(file);
    }
  };

  const handleDragOver = (e: DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    setIsDragging(true);
  };

  const handleDragLeave = (e: DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    setIsDragging(false);
  };

  const handleDrop = (e: DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    setIsDragging(false);
    const file = e.dataTransfer.files?.[0] || null;
    if (file && validateClientSideFile(file)) {
      resetFileState(file);
    }
  };

  const handleDownloadTemplate = async () => {
    setIsTemplateLoading(true);
    setErrorMessage(null);
    try {
      await userImportService.downloadTemplate();
    } catch (err: unknown) {
      setErrorMessage(err instanceof Error ? err.message : 'Lỗi khi tải file mẫu Excel.');
    } finally {
      setIsTemplateLoading(false);
    }
  };

  const handleRunPreview = async () => {
    if (!selectedFile) {
      setErrorMessage('Vui lòng chọn file Excel (.xlsx) trước khi kiểm tra.');
      return;
    }

    setIsPreviewLoading(true);
    setErrorMessage(null);
    setConfirmResult(null);

    try {
      const result = await userImportService.previewImport(selectedFile);
      setPreviewData(result);
      if (!result.canConfirm && result.missingColumns.length > 0) {
        setErrorMessage(result.message);
      }
    } catch (err: unknown) {
      setPreviewData(null);
      if (err instanceof ApiError) {
        setErrorMessage(err.message);
      } else if (err instanceof Error) {
        setErrorMessage(err.message);
      } else {
        setErrorMessage('Không thể kiểm tra file Excel.');
      }
    } finally {
      setIsPreviewLoading(false);
    }
  };

  const handleConfirmImport = async () => {
    if (!selectedFile || !previewData || !previewData.canConfirm) {
      return;
    }

    setShowConfirmModal(false);
    setIsConfirmLoading(true);
    setErrorMessage(null);

    try {
      const res = await userImportService.confirmImport(selectedFile);
      setConfirmResult(res);
      setPreviewData(null);
    } catch (err: unknown) {
      if (err instanceof ApiError) {
        setErrorMessage(err.message);
      } else if (err instanceof Error) {
        setErrorMessage(err.message);
      } else {
        setErrorMessage('Quá trình xác nhận import thất bại.');
      }
    } finally {
      setIsConfirmLoading(false);
    }
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '20px' }}>
      {/* 1. Top Header Banner */}
      <div
        className="ui-card"
        style={{
          padding: '20px 24px',
          borderLeft: '5px solid #0284c7',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          flexWrap: 'wrap',
          gap: '16px'
        }}
      >
        <div>
          <div style={{ display: 'flex', alignItems: 'center', gap: '10px' }}>
            <Users size={22} color="#0284c7" />
            <h2 style={{ fontSize: '18px', fontWeight: 800, color: 'var(--text-heading)', margin: 0 }}>
              Quản lý Người dùng – Import Danh sách Tài khoản từ Excel (.xlsx)
            </h2>
            <span
              style={{
                fontSize: '11px',
                fontWeight: 800,
                backgroundColor: '#eff6ff',
                color: '#1d4ed8',
                padding: '2px 10px',
                borderRadius: '9999px',
                border: '1px solid #bfdbfe'
              }}
            >
              ADMIN ONLY
            </span>
          </div>
          <p style={{ fontSize: '13px', color: 'var(--text-muted)', marginTop: '4px' }}>
            Quy trình 2 bước an toàn: <strong>Bước 1 (Preview & Kiểm tra lỗi)</strong> ➔{' '}
            <strong>Bước 2 (Xác nhận khởi tạo Identity & Phân quyền RBAC)</strong>.
          </p>
        </div>

        <button
          onClick={handleDownloadTemplate}
          disabled={isTemplateLoading}
          style={{
            display: 'flex',
            alignItems: 'center',
            gap: '8px',
            padding: '9px 16px',
            borderRadius: '10px',
            backgroundColor: '#f8fafc',
            border: '1px solid #cbd5e1',
            color: '#0f172a',
            fontSize: '13px',
            fontWeight: 700,
            cursor: 'pointer'
          }}
        >
          {isTemplateLoading ? <Loader2 size={16} /> : <Download size={16} color="#0284c7" />}
          <span>Tải File Excel Mẫu (.xlsx)</span>
        </button>
      </div>

      {/* 2. Policy & Privacy Notice Banner */}
      <div
        style={{
          padding: '12px 18px',
          borderRadius: '12px',
          backgroundColor: '#f0fdf4',
          border: '1px solid #bbf7d0',
          display: 'flex',
          alignItems: 'flex-start',
          gap: '10px',
          fontSize: '12.5px',
          color: '#166534'
        }}
      >
        <ShieldCheck size={18} color="#16a34a" style={{ flexShrink: 0, marginTop: '1px' }} />
        <div>
          <strong>Chính sách Giao dịch & Quyền riêng tư Nghiên cứu (ALL_OR_NOTHING_ATOMIC):</strong>
          <ul style={{ margin: '4px 0 0 18px', padding: 0, lineHeight: 1.5 }}>
            <li>
              Chỉ chấp nhận 3 vai trò nghiệp vụ: <code>Leader</code>, <code>Lecturer</code>, <code>Student</code> (Từ chối gán quyền <code>Admin</code> qua Excel).
            </li>
            <li>
              Hệ thống chỉ cho phép xác nhận Import khi <strong>100% dòng trong file hợp lệ</strong>. Mật khẩu khởi tạo được sinh ngẫu nhiên mật mã học cho từng người dùng và băm PBKDF2, tuyệt đối không lưu văn bản thuần hoặc xuất ra màn hình.
            </li>
            <li>
              <code>ParticipantCode</code> là mã ẩn danh tùy chọn dành cho đối tượng tham gia thực nghiệm, tách biệt hoàn toàn với họ tên và email.
            </li>
          </ul>
        </div>
      </div>

      {/* 3. Upload & Drag-and-Drop Zone */}
      <div className="ui-card" style={{ padding: '24px' }}>
        <div
          onDragOver={handleDragOver}
          onDragLeave={handleDragLeave}
          onDrop={handleDrop}
          onClick={() => fileInputRef.current?.click()}
          style={{
            border: `2px dashed ${isDragging ? '#0284c7' : '#cbd5e1'}`,
            borderRadius: '14px',
            padding: '28px 20px',
            textAlign: 'center',
            backgroundColor: isDragging ? '#f0f9ff' : 'var(--bg-body)',
            cursor: 'pointer',
            transition: 'all 0.2s ease'
          }}
        >
          <input
            ref={fileInputRef}
            type="file"
            accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
            onChange={handleFileSelect}
            style={{ display: 'none' }}
          />
          <UploadCloud size={38} color="#0284c7" style={{ margin: '0 auto 10px' }} />
          <div style={{ fontSize: '14px', fontWeight: 700, color: 'var(--text-heading)' }}>
            {selectedFile ? (
              <span style={{ color: '#0284c7' }}>
                Đã chọn file: {selectedFile.name} ({(selectedFile.size / 1024).toFixed(1)} KB)
              </span>
            ) : (
              'Kéo thả file Excel (.xlsx) vào đây hoặc nhấn để chọn file từ máy tính'
            )}
          </div>
          <div style={{ fontSize: '12px', color: 'var(--text-muted)', marginTop: '4px' }}>
            Cột bắt buộc: <strong>UserCode, FullName, Email, Role</strong> • Cột tùy chọn:{' '}
            <strong>ClassCode, FacultyCode, ParticipantCode</strong> (Tối đa 5MB, 500 dòng)
          </div>
        </div>

        {/* Action Buttons */}
        <div
          style={{
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'space-between',
            flexWrap: 'wrap',
            gap: '12px',
            marginTop: '18px'
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: '10px' }}>
            <button
              type="button"
              onClick={handleRunPreview}
              disabled={!selectedFile || isPreviewLoading || isConfirmLoading}
              style={{
                display: 'flex',
                alignItems: 'center',
                gap: '8px',
                padding: '10px 18px',
                borderRadius: '10px',
                backgroundColor: !selectedFile || isPreviewLoading ? '#94a3b8' : '#0284c7',
                color: '#ffffff',
                fontSize: '13px',
                fontWeight: 700,
                cursor: !selectedFile || isPreviewLoading ? 'not-allowed' : 'pointer'
              }}
            >
              {isPreviewLoading ? <Loader2 size={16} /> : <FileSpreadsheet size={16} />}
              <span>1. Kiểm tra & Xem trước dữ liệu (Preview)</span>
            </button>

            {selectedFile && (
              <button
                type="button"
                onClick={() => resetFileState(null)}
                style={{
                  display: 'flex',
                  alignItems: 'center',
                  gap: '6px',
                  padding: '10px 14px',
                  borderRadius: '10px',
                  backgroundColor: '#f1f5f9',
                  color: '#475569',
                  fontSize: '12px',
                  fontWeight: 600,
                  cursor: 'pointer'
                }}
              >
                <RefreshCw size={14} />
                <span>Chọn lại file</span>
              </button>
            )}
          </div>

          {/* Step 2 Confirm Button: Strictly disabled unless previewData.canConfirm === true */}
          <button
            type="button"
            disabled={!previewData || !previewData.canConfirm || isConfirmLoading}
            onClick={() => setShowConfirmModal(true)}
            style={{
              display: 'flex',
              alignItems: 'center',
              gap: '8px',
              padding: '10px 20px',
              borderRadius: '10px',
              backgroundColor:
                !previewData || !previewData.canConfirm || isConfirmLoading ? '#cbd5e1' : '#10b981',
              color: '#ffffff',
              fontSize: '13px',
              fontWeight: 800,
              cursor:
                !previewData || !previewData.canConfirm || isConfirmLoading ? 'not-allowed' : 'pointer',
              boxShadow:
                previewData && previewData.canConfirm
                  ? '0 4px 12px rgba(16, 185, 129, 0.25)'
                  : 'none'
            }}
          >
            {isConfirmLoading ? <Loader2 size={16} /> : <CheckCircle2 size={16} />}
            <span>2. Xác nhận Import vào Hệ thống</span>
          </button>
        </div>

        {/* Error Alert */}
        {errorMessage && (
          <div
            role="alert"
            style={{
              marginTop: '16px',
              padding: '12px 16px',
              borderRadius: '10px',
              backgroundColor: '#fef2f2',
              border: '1px solid #fecaca',
              color: '#b91c1c',
              fontSize: '13px',
              fontWeight: 600,
              display: 'flex',
              alignItems: 'center',
              gap: '10px'
            }}
          >
            <XCircle size={18} color="#dc2626" style={{ flexShrink: 0 }} />
            <span>{errorMessage}</span>
          </div>
        )}
      </div>

      {/* 4. Confirmation Modal Dialog */}
      {showConfirmModal && previewData && (
        <div
          style={{
            position: 'fixed',
            inset: 0,
            backgroundColor: 'rgba(15, 23, 42, 0.55)',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            zIndex: 100,
            padding: '20px'
          }}
        >
          <div
            className="ui-card"
            style={{
              maxWidth: '480px',
              width: '100%',
              padding: '24px',
              borderRadius: '16px',
              boxShadow: '0 20px 50px rgba(0, 0, 0, 0.3)'
            }}
          >
            <h3 style={{ fontSize: '17px', fontWeight: 800, color: 'var(--text-heading)', margin: 0 }}>
              Xác nhận Tạo Tài khoản Người dùng
            </h3>
            <p style={{ fontSize: '13px', color: 'var(--text-muted)', marginTop: '8px', lineHeight: 1.5 }}>
              Bạn sắp khởi tạo <strong>{previewData.validRows} tài khoản</strong> vào hệ thống ASP.NET Core Identity
              theo chính sách giao dịch nguyên tử (<code>{previewData.transactionPolicy}</code>).
            </p>
            <div
              style={{
                marginTop: '12px',
                padding: '10px 12px',
                borderRadius: '10px',
                backgroundColor: '#eff6ff',
                border: '1px solid #bfdbfe',
                fontSize: '12px',
                color: '#1e40af'
              }}
            >
              Mật khẩu khởi tạo sẽ được sinh ngẫu nhiên và băm bảo mật. Các tài khoản được tạo ở trạng thái yêu cầu kích hoạt mật khẩu lần đầu.
            </div>
            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '10px', marginTop: '20px' }}>
              <button
                type="button"
                onClick={() => setShowConfirmModal(false)}
                style={{
                  padding: '8px 16px',
                  borderRadius: '8px',
                  backgroundColor: '#f1f5f9',
                  color: '#475569',
                  fontSize: '13px',
                  fontWeight: 600,
                  cursor: 'pointer'
                }}
              >
                Hủy bỏ
              </button>
              <button
                type="button"
                onClick={handleConfirmImport}
                style={{
                  padding: '8px 18px',
                  borderRadius: '8px',
                  backgroundColor: '#10b981',
                  color: '#ffffff',
                  fontSize: '13px',
                  fontWeight: 700,
                  cursor: 'pointer'
                }}
              >
                Đồng ý & Thực thi Import
              </button>
            </div>
          </div>
        </div>
      )}

      {/* 5. Preview Results Section */}
      {previewData && (
        <div className="ui-card" style={{ padding: '24px', display: 'flex', flexDirection: 'column', gap: '18px' }}>
          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: '10px' }}>
            <h3 style={{ fontSize: '16px', fontWeight: 800, color: 'var(--text-heading)', margin: 0 }}>
              Kết quả Kiểm tra Xem trước (Preview Summary)
            </h3>
            <span
              style={{
                padding: '4px 12px',
                borderRadius: '9999px',
                fontSize: '12px',
                fontWeight: 700,
                backgroundColor: previewData.canConfirm ? '#ecfdf5' : '#fef2f2',
                color: previewData.canConfirm ? '#059669' : '#dc2626',
                border: `1px solid ${previewData.canConfirm ? '#a7f3d0' : '#fecaca'}`
              }}
            >
              {previewData.canConfirm ? 'Sẵn sàng xác nhận Import' : 'Có lỗi dữ liệu – Chưa thể Import'}
            </span>
          </div>

          {/* 8 Metric Summary Badges */}
          <div
            style={{
              display: 'grid',
              gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))',
              gap: '12px'
            }}
          >
            {[
              { label: 'Tổng số dòng', value: previewData.totalRows, color: '#0284c7', bg: '#f0f9ff' },
              { label: 'Dòng hợp lệ', value: previewData.validRows, color: '#059669', bg: '#ecfdf5' },
              { label: 'Dòng lỗi', value: previewData.invalidRows, color: '#dc2626', bg: '#fef2f2' },
              { label: 'Tài khoản đã tồn tại', value: previewData.existingAccountCount, color: '#d97706', bg: '#fffbeb' },
              { label: 'Trùng Email', value: previewData.duplicateEmailCount, color: '#dc2626', bg: '#fef2f2' },
              { label: 'Trùng UserCode', value: previewData.duplicateUserCodeCount, color: '#dc2626', bg: '#fef2f2' },
              { label: 'Role không hợp lệ', value: previewData.invalidRoleCount, color: '#dc2626', bg: '#fef2f2' },
              { label: 'ClassCode không tồn tại', value: previewData.missingClassCodeCount, color: '#dc2626', bg: '#fef2f2' }
            ].map((stat, idx) => (
              <div
                key={idx}
                style={{
                  padding: '12px 14px',
                  borderRadius: '12px',
                  backgroundColor: stat.bg,
                  border: `1px solid ${stat.color}25`
                }}
              >
                <div style={{ fontSize: '11.5px', fontWeight: 600, color: '#475569' }}>{stat.label}</div>
                <div style={{ fontSize: '20px', fontWeight: 800, color: stat.color, marginTop: '2px' }}>
                  {stat.value}
                </div>
              </div>
            ))}
          </div>

          {/* Preview Rows Table */}
          <div style={{ overflowX: 'auto' }}>
            <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: '13px', textAlign: 'left' }}>
              <thead>
                <tr style={{ backgroundColor: '#f8fafc', borderBottom: '2px solid #e2e8f0', color: '#475569' }}>
                  <th style={{ padding: '10px 12px' }}>Dòng</th>
                  <th style={{ padding: '10px 12px' }}>UserCode</th>
                  <th style={{ padding: '10px 12px' }}>FullName</th>
                  <th style={{ padding: '10px 12px' }}>Email</th>
                  <th style={{ padding: '10px 12px' }}>Role</th>
                  <th style={{ padding: '10px 12px' }}>Class / Faculty</th>
                  <th style={{ padding: '10px 12px' }}>ParticipantCode</th>
                  <th style={{ padding: '10px 12px' }}>Trạng thái & Chi tiết kiểm tra</th>
                </tr>
              </thead>
              <tbody>
                {previewData.rows.map(row => (
                  <tr
                    key={row.rowNumber}
                    style={{
                      borderBottom: '1px solid #f1f5f9',
                      backgroundColor: row.isValid ? 'transparent' : '#fff5f5'
                    }}
                  >
                    <td style={{ padding: '10px 12px', fontWeight: 700 }}>#{row.rowNumber}</td>
                    <td style={{ padding: '10px 12px', fontFamily: 'monospace', fontWeight: 700 }}>
                      {row.userCode || '—'}
                    </td>
                    <td style={{ padding: '10px 12px', fontWeight: 600 }}>{row.fullName || '—'}</td>
                    <td style={{ padding: '10px 12px' }}>{row.email || '—'}</td>
                    <td style={{ padding: '10px 12px' }}>
                      <span
                        style={{
                          padding: '2px 8px',
                          borderRadius: '9999px',
                          fontSize: '11px',
                          fontWeight: 700,
                          backgroundColor: row.normalizedRole ? '#eff6ff' : '#fef2f2',
                          color: row.normalizedRole ? '#1d4ed8' : '#dc2626'
                        }}
                      >
                        {row.role || 'Trống'}
                      </span>
                    </td>
                    <td style={{ padding: '10px 12px', fontSize: '12px', color: 'var(--text-muted)' }}>
                      {row.classCode || '—'} / {row.facultyCode || '—'}
                    </td>
                    <td style={{ padding: '10px 12px', fontFamily: 'monospace', fontSize: '12px' }}>
                      {row.participantCode || <span style={{ color: '#94a3b8' }}>(Không tham gia)</span>}
                    </td>
                    <td style={{ padding: '10px 12px' }}>
                      {row.isValid ? (
                        <div style={{ display: 'flex', flexDirection: 'column', gap: '2px' }}>
                          <span
                            style={{
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: '4px',
                              color: '#059669',
                              fontWeight: 700
                            }}
                          >
                            <CheckCircle2 size={14} />
                            <span>Hợp lệ</span>
                          </span>
                          {row.warnings.map((w, i) => (
                            <span
                              key={i}
                              style={{
                                display: 'inline-flex',
                                alignItems: 'center',
                                gap: '4px',
                                fontSize: '11px',
                                color: '#b45309'
                              }}
                            >
                              <Info size={12} />
                              <span>{w}</span>
                            </span>
                          ))}
                        </div>
                      ) : (
                        <div style={{ display: 'flex', flexDirection: 'column', gap: '3px' }}>
                          <span
                            style={{
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: '4px',
                              color: '#dc2626',
                              fontWeight: 700
                            }}
                          >
                            <AlertTriangle size={14} />
                            <span>{row.status}</span>
                          </span>
                          {row.errors.map((errText, i) => (
                            <div key={i} style={{ fontSize: '11.5px', color: '#b91c1c' }}>
                              • {errText}
                            </div>
                          ))}
                        </div>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* 6. Confirm Import Report Section */}
      {confirmResult && (
        <div
          className="ui-card"
          style={{
            padding: '24px',
            borderLeft: '5px solid #10b981',
            display: 'flex',
            flexDirection: 'column',
            gap: '16px'
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: '10px' }}>
              <CheckCircle2 size={24} color="#10b981" />
              <div>
                <h3 style={{ fontSize: '16px', fontWeight: 800, color: 'var(--text-heading)', margin: 0 }}>
                  {confirmResult.message}
                </h3>
                <div style={{ fontSize: '12px', color: 'var(--text-muted)', marginTop: '2px' }}>
                  Mã phiên Import: <code>{confirmResult.importId}</code> • Thời điểm:{' '}
                  {new Date(confirmResult.importedAt).toLocaleString('vi-VN')}
                </div>
              </div>
            </div>
            <span
              style={{
                padding: '4px 12px',
                borderRadius: '9999px',
                backgroundColor: '#ecfdf5',
                color: '#059669',
                fontSize: '12px',
                fontWeight: 800
              }}
            >
              Thành công: {confirmResult.createdCount}/{confirmResult.totalRows} tài khoản
            </span>
          </div>

          <div
            style={{
              padding: '10px 14px',
              borderRadius: '10px',
              backgroundColor: '#f8fafc',
              border: '1px solid #e2e8f0',
              fontSize: '12px',
              color: '#334155'
            }}
          >
            <strong>Cơ chế kích hoạt bảo mật:</strong> {confirmResult.activationNotice}
          </div>

          <div style={{ overflowX: 'auto' }}>
            <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: '13px', textAlign: 'left' }}>
              <thead>
                <tr style={{ backgroundColor: '#f8fafc', borderBottom: '2px solid #e2e8f0', color: '#475569' }}>
                  <th style={{ padding: '10px 12px' }}>UserCode</th>
                  <th style={{ padding: '10px 12px' }}>Họ và tên</th>
                  <th style={{ padding: '10px 12px' }}>Email</th>
                  <th style={{ padding: '10px 12px' }}>Vai trò đã gán</th>
                  <th style={{ padding: '10px 12px' }}>Lớp / Khoa</th>
                  <th style={{ padding: '10px 12px' }}>ParticipantCode</th>
                  <th style={{ padding: '10px 12px' }}>Trạng thái tài khoản</th>
                </tr>
              </thead>
              <tbody>
                {confirmResult.createdUsers.map(u => (
                  <tr key={u.userId} style={{ borderBottom: '1px solid #f1f5f9' }}>
                    <td style={{ padding: '10px 12px', fontWeight: 700, fontFamily: 'monospace' }}>{u.userCode}</td>
                    <td style={{ padding: '10px 12px', fontWeight: 600 }}>{u.fullName}</td>
                    <td style={{ padding: '10px 12px' }}>{u.email}</td>
                    <td style={{ padding: '10px 12px' }}>
                      <span
                        style={{
                          padding: '2px 8px',
                          borderRadius: '9999px',
                          fontSize: '11px',
                          fontWeight: 700,
                          backgroundColor: '#eff6ff',
                          color: '#1d4ed8'
                        }}
                      >
                        {u.role}
                      </span>
                    </td>
                    <td style={{ padding: '10px 12px', fontSize: '12px' }}>
                      {u.classCode || '—'} / {u.facultyCode || '—'}
                    </td>
                    <td style={{ padding: '10px 12px', fontFamily: 'monospace', fontSize: '12px' }}>
                      {u.participantCode || '—'}
                    </td>
                    <td style={{ padding: '10px 12px', color: '#059669', fontWeight: 600, fontSize: '12px' }}>
                      Đã tạo (Chờ thiết lập mật khẩu lần đầu)
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
};
