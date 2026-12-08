import React from 'react';

const MAP: Record<string, [string, string]> = {
  New: ['Mới tiếp nhận', 'info'],
  Contacted: ['Đã liên hệ', 'primary'],
  Qualified: ['Đủ điều kiện', 'primary'],
  Quoted: ['Đã báo giá', 'warning'],
  Converted: ['Đã chuyển HĐ', 'success'],
  Lost: ['Mất khách', 'secondary'],
  Draft: ['Nháp', 'secondary'],
  PendingApproval: ['Chờ duyệt CK >10%', 'warning'],
  Approved: ['Đã duyệt', 'info'],
  Rejected: ['Từ chối', 'danger'],
  Sent: ['Đã gửi KH', 'info'],
  Accepted: ['Khách đồng ý', 'primary'],
  Expired: ['Hết hạn', 'danger'],
  Signed: ['Đã ký HĐ', 'primary'],
  Deposited: ['Đã đặt cọc', 'warning'],
  Paid: ['Thanh toán đủ', 'info'],
  InTransit: ['Đang vận chuyển', 'primary'],
  Delivered: ['Đã bàn giao', 'success'],
  Closed: ['Đã đóng hồ sơ', 'success'],
  Cancelled: ['Đã hủy', 'danger'],
  Pending: ['Chờ duyệt', 'warning'],
  Approved1: ['Duyệt cấp 1', 'info'],
  Approved2: ['Chốt duyệt C2', 'success'],
  Issued: ['Đã phát hành', 'success'],
  Available: ['Sẵn sàng bán', 'success'],
  Reserved: ['Đang giữ chỗ', 'warning'],
  InDelivery: ['Đang giao xe', 'primary'],
  Sold: ['Đã xuất bán', 'secondary'],
  Passed: ['Đạt PDI', 'success'],
  Failed: ['Lỗi PDI', 'danger'],
};

export const StatusBadge: React.FC<{ status?: string | null }> = ({ status }) => {
  const key = status || '—';
  const [label, cls] = MAP[key] || [key, 'secondary'];
  return <span className={`badge ${cls}`}>{label}</span>;
};
