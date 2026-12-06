const START_ERROR_MESSAGES: Record<string, string> = {
  INSUFFICIENT_MEMBERS: 'Nhóm chưa đủ số thành viên tối thiểu để bắt đầu.',
  INVALID_MEMBER: 'Nhóm có thành viên không còn hợp lệ. Vui lòng liên hệ giảng viên hoặc quản trị viên.',
  GROUP_FULL: 'Số thành viên hiện tại vượt giới hạn cho phép của lớp hoặc chủ đề.',
  INVALID_STATE: 'Nhóm chưa thể bắt đầu ở trạng thái hiện tại. Dữ liệu có thể vừa thay đổi.',
  RESERVATION_EXPIRED: 'Thời hạn giữ chỗ đã hết. Nhóm đang chờ hệ thống giải phóng.',
}

export function startGroupErrorMessage(code: string, fallback: string): string {
  return START_ERROR_MESSAGES[code] ?? fallback
}
