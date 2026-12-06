import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from './errors'
import { apiClient } from './http'
import { studentApi } from './student'

const request = {
  id: 21, classId: 3, lecturerGroupId: 4, type: 'PROPOSAL', status: 'PENDING',
  topicId: null, studentGroupId: null, submittedById: 8,
  proposedTitle: 'Đề xuất', proposedDescription: 'Mô tả', proposedObjective: 'Mục tiêu',
  createdAt: '2026-11-10T00:00:00Z',
} as const

afterEach(() => vi.restoreAllMocks())

describe('student request API', () => {
  it('uses backend paging for request history and exact class/request ids', async () => {
    const get = vi.spyOn(apiClient, 'get')
      .mockResolvedValueOnce({ data: { success: true, data: { items: [request], total: 1, page: 2, pageSize: 10 }, message: null } })
      .mockResolvedValueOnce({ data: { success: true, data: request, message: null } })

    const page = await studentApi.listRequests(3, { page: 2, pageSize: 10 })
    await studentApi.getRequest(3, 21)

    expect(page.total).toBe(1)
    expect(get).toHaveBeenNthCalledWith(1, '/student/classes/3/requests', { params: { page: 2, pageSize: 10 } })
    expect(get).toHaveBeenNthCalledWith(2, '/student/classes/3/requests/21', { params: undefined })
  })

  it('posts registration with route ids and optional note payload', async () => {
    const post = vi.spyOn(apiClient, 'post').mockResolvedValue({
      data: { success: true, data: { ...request, type: 'REGISTER', topicId: 9 }, message: null },
    })
    await studentApi.submitRegistration(3, 4, 9, { studentNote: 'Xin duyệt' })
    expect(post).toHaveBeenCalledWith('/student/classes/3/lecturer-groups/4/topics/9/register', { studentNote: 'Xin duyệt' })
  })

  it('posts the complete proposal payload and preserves 409 business errors', async () => {
    const payload = {
      title: 'Đề xuất', description: 'Mô tả', objective: 'Mục tiêu', technologies: 'Vue',
      field: 'Web', difficulty: 'MEDIUM' as const, studentNote: null,
    }
    const post = vi.spyOn(apiClient, 'post').mockResolvedValue({ data: { success: true, data: request, message: null } })
    await studentApi.submitProposal(3, 4, payload)
    expect(post).toHaveBeenCalledWith('/student/classes/3/lecturer-groups/4/proposals', payload)

    const conflict = new ApiError(409, 'DUPLICATE', 'Yêu cầu đang chờ duyệt.')
    post.mockRejectedValueOnce(conflict)
    await expect(studentApi.submitProposal(3, 4, payload)).rejects.toBe(conflict)
  })
})

describe('student invitation API', () => {
  it('uses exact leader and recipient routes and payloads', async () => {
    const invitation = { id: 7, status: 'PENDING' }
    const get = vi.spyOn(apiClient, 'get').mockResolvedValue({ data: { success: true, data: { items: [invitation], total: 1, page: 1, pageSize: 10 }, message: null } })
    const post = vi.spyOn(apiClient, 'post').mockResolvedValue({ data: { success: true, data: invitation, message: null } })

    await studentApi.listInvitationCandidates(3, { page: 2, pageSize: 10, keyword: 'SV' })
    await studentApi.listOutgoingInvitations(3, { page: 1, pageSize: 10, status: 'PENDING' })
    await studentApi.listInvitations({ page: 1, pageSize: 20, status: 'PENDING' })
    await studentApi.sendInvitation(3, 12)
    await studentApi.cancelInvitation(3, 7)
    await studentApi.acceptInvitation(7)
    await studentApi.declineInvitation(8)

    expect(get).toHaveBeenNthCalledWith(1, '/student/classes/3/my-group/invitation-candidates', { params: { page: 2, pageSize: 10, keyword: 'SV' } })
    expect(get).toHaveBeenNthCalledWith(2, '/student/classes/3/my-group/invitations', { params: { page: 1, pageSize: 10, status: 'PENDING' } })
    expect(get).toHaveBeenNthCalledWith(3, '/student/invitations', { params: { page: 1, pageSize: 20, status: 'PENDING' } })
    expect(post).toHaveBeenNthCalledWith(1, '/student/classes/3/my-group/invitations', { studentId: 12 })
    expect(post).toHaveBeenNthCalledWith(2, '/student/classes/3/my-group/invitations/7/cancel', {})
    expect(post).toHaveBeenNthCalledWith(3, '/student/invitations/7/accept', {})
    expect(post).toHaveBeenNthCalledWith(4, '/student/invitations/8/decline', {})
  })

  it('preserves a null my-group response for students without a group', async () => {
    vi.spyOn(apiClient, 'get').mockResolvedValue({ data: { success: true, data: null, message: null } })
    await expect(studentApi.getMyGroup(5)).resolves.toBeNull()
  })

  it('starts the current group without sending a request body', async () => {
    const post = vi.spyOn(apiClient, 'post').mockResolvedValue({
      data: { success: true, data: { groupId: 2, assignmentId: 9, progressStatus: 'IN_PROGRESS' }, message: null },
    })
    await studentApi.startMyGroup(5)
    expect(post).toHaveBeenCalledWith('/student/classes/5/my-group/start')
  })

  it('loads current-group progress with backend paging', async () => {
    const get = vi.spyOn(apiClient, 'get').mockResolvedValue({
      data: { success: true, data: { items: [{ id: 4, status: 'SUSPENDED' }], total: 1, page: 2, pageSize: 10 }, message: null },
    })
    const result = await studentApi.listMyGroupProgress(5, { page: 2, pageSize: 10 })
    expect(result.total).toBe(1)
    expect(get).toHaveBeenCalledWith('/student/classes/5/my-group/progress', { params: { page: 2, pageSize: 10 } })
  })

  it('uses exact leave and transfer-leader contracts', async () => {
    const post = vi.spyOn(apiClient, 'post')
      .mockResolvedValueOnce({ data: { success: true, data: { groupId: 2, studentId: 10 }, message: null } })
      .mockResolvedValueOnce({ data: { success: true, data: { groupId: 2, previousLeaderStudentId: 10, leaderStudentId: 12, changed: true }, message: null } })

    await studentApi.leaveMyGroup(5)
    await studentApi.transferMyGroupLeader(5, { newLeaderStudentId: 12 })

    expect(post).toHaveBeenNthCalledWith(1, '/student/classes/5/my-group/leave')
    expect(post).toHaveBeenNthCalledWith(2, '/student/classes/5/my-group/leader/transfer', { newLeaderStudentId: 12 })
  })
})
