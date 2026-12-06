import { flushPromises, mount } from '@vue/test-utils'
import ElementPlus, { ElMessageBox } from 'element-plus'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { studentApi } from '@/api/student'
import { ApiError } from '@/api/errors'
import StudentMyGroupView from './StudentMyGroupView.vue'
import type { StudentCurrentGroupDto } from '@/api/types'

const group = (overrides: Partial<StudentCurrentGroupDto> = {}): StudentCurrentGroupDto => ({
  id: 2, classId: 5, name: 'Nhóm thử nghiệm', status: 'ACTIVE',
  leaderStudentId: 10, leaderStudentCode: 'SV10', leaderName: 'Leader', isLeader: true,
  createdAt: '2026-11-01T00:00:00Z', members: [], assignmentId: 7, topicId: 9,
  topicCode: 'DEMO-01', topicTitle: 'Chủ đề mẫu', progressStatus: 'NOT_STARTED',
  activeMemberCount: 2, minGroupSize: 2, effectiveMaxMember: 4,
  isAwaitingMembers: false, reservationExpiresAt: '2026-11-20T08:00:00Z', isReservationExpired: false,
  canStart: true, canLeave: false, canTransferLeader: true, ...overrides,
})

function render() {
  return mount(StudentMyGroupView, {
    props: { classId: '5' },
    global: { plugins: [ElementPlus], stubs: { RouterLink: { template: '<a><slot /></a>' } } },
  })
}

beforeEach(() => {
  vi.spyOn(studentApi, 'listInvitationCandidates').mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 10 })
  vi.spyOn(studentApi, 'listOutgoingInvitations').mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 10 })
  vi.spyOn(studentApi, 'listMyGroupProgress').mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 10 })
})
afterEach(() => vi.restoreAllMocks())

describe('StudentMyGroupView start assignment', () => {
  it('shows assignment data but hides start for a regular member', async () => {
    vi.spyOn(studentApi, 'getMyGroup').mockResolvedValue(group({ isLeader: false, canStart: false, isAwaitingMembers: true }))
    const wrapper = render(); await flushPromises()
    expect(wrapper.text()).toContain('Chủ đề mẫu')
    expect(wrapper.text()).toContain('Đang bổ sung thành viên')
    expect(wrapper.text()).not.toContain('Bắt đầu thực hiện')
  })

  it('shows an expired reservation waiting for the worker and keeps start hidden', async () => {
    vi.spyOn(studentApi, 'getMyGroup').mockResolvedValue(group({
      isLeader: false, canStart: false, isReservationExpired: true,
      reservationExpiresAt: '2026-11-12T08:00:00Z',
    }))
    const wrapper = render(); await flushPromises()
    expect(wrapper.text()).toContain('Đã hết hạn, đang chờ giải phóng')
    expect(wrapper.text()).toContain('Hạn giữ chỗ')
    expect(wrapper.text()).not.toContain('Bắt đầu thực hiện')
  })

  it('does not call start when confirmation is cancelled', async () => {
    vi.spyOn(studentApi, 'getMyGroup').mockResolvedValue(group())
    const start = vi.spyOn(studentApi, 'startMyGroup')
    vi.spyOn(ElMessageBox, 'confirm').mockRejectedValue('cancel')
    const wrapper = render(); await flushPromises()
    await wrapper.get('.start-actions button').trigger('click'); await flushPromises()
    expect(start).not.toHaveBeenCalled()
  })

  it('starts once and reloads group and outgoing invitations', async () => {
    const getGroup = vi.spyOn(studentApi, 'getMyGroup')
      .mockResolvedValueOnce(group())
      .mockResolvedValueOnce(group({ progressStatus: 'IN_PROGRESS', canStart: false }))
    vi.spyOn(studentApi, 'listInvitationCandidates').mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 10 })
    const outgoing = vi.spyOn(studentApi, 'listOutgoingInvitations').mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 10 })
    const start = vi.spyOn(studentApi, 'startMyGroup').mockResolvedValue({ groupId: 2, assignmentId: 7, progressStatus: 'IN_PROGRESS', startedAt: '2026-11-12T00:00:00Z', startedById: 10, activeMemberCount: 2, isAwaitingMembers: false })
    vi.spyOn(ElMessageBox, 'confirm').mockImplementation(async () => undefined as never)
    const wrapper = render(); await flushPromises()
    await wrapper.get('.start-actions button').trigger('click'); await flushPromises()
    expect(start).toHaveBeenCalledTimes(1)
    expect(start).toHaveBeenCalledWith(5)
    expect(getGroup).toHaveBeenCalledTimes(2)
    expect(outgoing).toHaveBeenCalledTimes(2)
    expect(wrapper.text()).toContain('Đang thực hiện')
  })

  it('reloads group conditions after a 409 conflict', async () => {
    const getGroup = vi.spyOn(studentApi, 'getMyGroup')
      .mockResolvedValueOnce(group())
      .mockResolvedValueOnce(group({ canStart: false }))
    vi.spyOn(studentApi, 'listInvitationCandidates').mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 10 })
    vi.spyOn(studentApi, 'listOutgoingInvitations').mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 10 })
    vi.spyOn(studentApi, 'startMyGroup').mockRejectedValue(new ApiError(409, 'INSUFFICIENT_MEMBERS', 'Conflict'))
    vi.spyOn(ElMessageBox, 'confirm').mockImplementation(async () => undefined as never)
    const wrapper = render(); await flushPromises()
    await wrapper.get('.start-actions button').trigger('click'); await flushPromises()
    expect(getGroup).toHaveBeenCalledTimes(2)
    expect(wrapper.text()).not.toContain('Bắt đầu thực hiện')
  })
})

describe('StudentMyGroupView membership actions', () => {
  it('shows leave from backend capability and does not call API when confirmation is cancelled', async () => {
    vi.spyOn(studentApi, 'getMyGroup').mockResolvedValue(group({
      isLeader: false, canStart: false, canLeave: true, canTransferLeader: false,
    }))
    const leave = vi.spyOn(studentApi, 'leaveMyGroup')
    vi.spyOn(ElMessageBox, 'confirm').mockRejectedValue('cancel')
    const wrapper = render(); await flushPromises()
    const button = wrapper.findAll('button').find(item => item.text().includes('Rời nhóm'))!
    await button.trigger('click'); await flushPromises()
    expect(leave).not.toHaveBeenCalled()
  })

  it('leaves without a body and clears the old group after reload', async () => {
    const getGroup = vi.spyOn(studentApi, 'getMyGroup')
      .mockResolvedValueOnce(group({ isLeader: false, canStart: false, canLeave: true, canTransferLeader: false }))
      .mockResolvedValueOnce(null)
    const leave = vi.spyOn(studentApi, 'leaveMyGroup').mockResolvedValue({
      groupId: 2, studentId: 11, leftAt: '2026-11-19T08:00:00Z',
      activeMemberCount: 1, isAwaitingMembers: true, canStart: false,
    })
    vi.spyOn(ElMessageBox, 'confirm').mockImplementation(async () => undefined as never)
    const wrapper = render(); await flushPromises()
    await wrapper.findAll('button').find(item => item.text().includes('Rời nhóm'))!.trigger('click')
    await flushPromises()
    expect(leave).toHaveBeenCalledTimes(1)
    expect(leave).toHaveBeenCalledWith(5)
    expect(getGroup).toHaveBeenCalledTimes(2)
    expect(wrapper.text()).toContain('Bạn chưa có nhóm')
    expect(wrapper.text()).not.toContain('Nhóm thử nghiệm')
  })

  it('transfers to a selected current member and reloads all capabilities', async () => {
    const leader = { studentId: 10, studentCode: 'SV10', fullName: 'Leader', isLeader: true, joinedAt: '2026-11-01T00:00:00Z' }
    const member = { studentId: 11, studentCode: 'SV11', fullName: 'Thành viên mới', isLeader: false, joinedAt: '2026-11-02T00:00:00Z' }
    const getGroup = vi.spyOn(studentApi, 'getMyGroup')
      .mockResolvedValueOnce(group({ members: [leader, member], canTransferLeader: true }))
      .mockResolvedValueOnce(group({
        leaderStudentId: 11, leaderStudentCode: 'SV11', leaderName: 'Thành viên mới', isLeader: false,
        members: [{ ...leader, isLeader: false }, { ...member, isLeader: true }],
        canTransferLeader: false, canLeave: true, canStart: false,
      }))
    vi.spyOn(studentApi, 'listInvitationCandidates').mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 10 })
    vi.spyOn(studentApi, 'listOutgoingInvitations').mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 10 })
    const transfer = vi.spyOn(studentApi, 'transferMyGroupLeader').mockResolvedValue({
      groupId: 2, previousLeaderStudentId: 10, leaderStudentId: 11, changed: true, changedAt: '2026-11-19T08:00:00Z',
    })
    const wrapper = render(); await flushPromises()
    await wrapper.findAll('button').find(item => item.text().includes('Chuyển trưởng nhóm'))!.trigger('click')
    await flushPromises()
    const select = wrapper.findComponent({ name: 'ElSelect' })
    select.vm.$emit('update:modelValue', 11); await flushPromises()
    await wrapper.findAll('button').find(item => item.text().includes('Xác nhận chuyển quyền'))!.trigger('click')
    await flushPromises()
    expect(transfer).toHaveBeenCalledWith(5, { newLeaderStudentId: 11 })
    expect(getGroup).toHaveBeenCalledTimes(2)
    expect(wrapper.text()).toContain('Rời nhóm')
    expect(wrapper.text()).not.toContain('Mời thành viên')
  })

  it('reloads capabilities after a transfer conflict', async () => {
    const getGroup = vi.spyOn(studentApi, 'getMyGroup')
      .mockResolvedValueOnce(group({
        members: [
          { studentId: 10, studentCode: 'SV10', fullName: 'Leader', isLeader: true, joinedAt: '2026-11-01T00:00:00Z' },
          { studentId: 11, studentCode: 'SV11', fullName: 'Member', isLeader: false, joinedAt: '2026-11-02T00:00:00Z' },
        ],
      }))
      .mockResolvedValueOnce(group({ isLeader: false, canTransferLeader: false, canLeave: true, canStart: false }))
    vi.spyOn(studentApi, 'listInvitationCandidates').mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 10 })
    vi.spyOn(studentApi, 'listOutgoingInvitations').mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 10 })
    vi.spyOn(studentApi, 'transferMyGroupLeader').mockRejectedValue(new ApiError(409, 'CONCURRENCY_CONFLICT', 'Conflict'))
    const wrapper = render(); await flushPromises()
    await wrapper.findAll('button').find(item => item.text().includes('Chuyển trưởng nhóm'))!.trigger('click'); await flushPromises()
    wrapper.findComponent({ name: 'ElSelect' }).vm.$emit('update:modelValue', 11); await flushPromises()
    await wrapper.findAll('button').find(item => item.text().includes('Xác nhận chuyển quyền'))!.trigger('click'); await flushPromises()
    expect(getGroup).toHaveBeenCalledTimes(2)
    expect(wrapper.text()).toContain('Rời nhóm')
  })
})

describe('StudentMyGroupView progress history', () => {
  it('shows paged progress returned by the current-group endpoint', async () => {
    vi.spyOn(studentApi, 'getMyGroup').mockResolvedValue(group({ progressStatus: 'SUSPENDED', isLeader: false, canStart: false }))
    vi.mocked(studentApi.listMyGroupProgress).mockResolvedValue({
      items: [{ id: 9, status: 'SUSPENDED', content: 'Tạm dừng để bổ sung dữ liệu', createdByName: 'GV hướng dẫn', createdAt: '2026-11-20T01:00:00Z' }],
      total: 11, page: 1, pageSize: 10,
    })
    const wrapper = render(); await flushPromises()
    expect(studentApi.listMyGroupProgress).toHaveBeenCalledWith(5, { page: 1, pageSize: 10 })
    expect(wrapper.text()).toContain('Lịch sử tiến độ')
    expect(wrapper.text()).toContain('Tạm dừng để bổ sung dữ liệu')
    expect(wrapper.text()).toContain('GV hướng dẫn')
    expect(wrapper.findComponent({ name: 'ElPagination' }).exists()).toBe(true)
  })

  it('shows retry state when progress history cannot be loaded', async () => {
    vi.spyOn(studentApi, 'getMyGroup').mockResolvedValue(group({ isLeader: false, canStart: false }))
    vi.mocked(studentApi.listMyGroupProgress).mockRejectedValue(new ApiError(500, 'ERROR', 'Không tải được lịch sử'))
    const wrapper = render(); await flushPromises()
    expect(wrapper.text()).toContain('Không tải được lịch sử')
    expect(wrapper.text()).toContain('Thử lại')
  })
})
