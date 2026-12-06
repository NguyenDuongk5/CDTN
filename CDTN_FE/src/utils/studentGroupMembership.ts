import { ErrorCodes } from '@/api/types'

export function groupMembershipErrorMessage(code: string | null, fallback: string): string {
  switch (code) {
    case ErrorCodes.LEADER_TRANSFER_REQUIRED:
      return 'Trưởng nhóm phải chuyển quyền cho thành viên khác trước khi rời nhóm.'
    case ErrorCodes.RESERVATION_EXPIRED:
      return 'Thời hạn giữ chỗ đã hết. Nhóm đang chờ hệ thống giải phóng.'
    case ErrorCodes.INVALID_MEMBER:
      return 'Thành viên nhận quyền không còn hợp lệ. Vui lòng tải lại danh sách nhóm.'
    case ErrorCodes.INVALID_STATE:
      return 'Trạng thái lớp, nhóm hoặc assignment đã thay đổi. Dữ liệu nhóm đang được làm mới.'
    case ErrorCodes.CONCURRENCY_CONFLICT:
      return 'Dữ liệu nhóm vừa được thay đổi bởi thao tác khác. Vui lòng thử lại.'
    default:
      return fallback
  }
}
