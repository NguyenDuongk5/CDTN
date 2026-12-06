import { describe, expect, it, vi } from 'vitest'
import type { TopicPeriodDto, UserInfo } from '@/api/types'
import { routes } from '@/router'
import { menuFor } from './navigation'
import {
  localDateToUtcIso,
  canCreateTopicPeriod,
  canFilterLeftMembers,
  canLeaveTopicPeriod,
  canViewPeriodMembers,
  joinAvailability,
  confirmBeforeMutation,
  isCurrentPeriodResponse,
  membershipLabel,
  ownerPeriodActions,
  topicPeriodPhase,
  validateTopicPeriodForm,
  validateTopicPeriodUpdate,
} from './topicPeriods'

function period(overrides: Partial<TopicPeriodDto> = {}): TopicPeriodDto {
  return {
    id: 1,
    name: 'Đợt 1',
    description: null,
    ownerId: 10,
    ownerName: 'Giảng viên',
    isPublic: true,
    facultyId: null,
    facultyCode: null,
    facultyName: null,
    maxMember: 5,
    joinedMemberCount: 1,
    remainingCapacity: 4,
    status: 'OPEN',
    isRegistrationOpen: false,
    allowProposal: true,
    startDate: '2026-11-03T00:00:00Z',
    endDate: '2026-11-10T00:00:00Z',
    myMembershipStatus: null,
    isOwner: false,
    createdAt: '2026-11-01T00:00:00Z',
    updatedAt: '2026-11-01T00:00:00Z',
    ...overrides,
  }
}

function user(overrides: Partial<UserInfo> = {}): UserInfo {
  return {
    id: 20, username: 'student', fullName: 'Sinh viên', email: null, phone: null,
    role: 'STUDENT', mustChangePassword: false,
    facultyId: null, facultyCode: null, facultyName: null,
    ...overrides,
  }
}

describe('topic period routes and menu', () => {
  const children = routes.find((route) => route.path === '/')!.children!

  it('không còn đăng ký route TopicPeriod', () => {
    expect(children.some((r) => String(r.path).startsWith('topic-periods'))).toBe(false)
    expect(children.some((r) => String(r.name ?? '').startsWith('topic-period'))).toBe(false)
  })

  it.each(['ADMIN', 'LECTURER', 'STUDENT'] as const)('ẩn menu đợt đăng ký với %s', (role) => {
    expect(menuFor(role, false).some((item) => item.path.startsWith('/topic-periods'))).toBe(false)
  })

  it('giữ route và menu quản lý lớp của Admin, giảng viên', () => {
    expect(children.find((r) => r.name === 'admin-classes')?.meta?.roles).toEqual(['ADMIN'])
    expect(children.find((r) => r.name === 'lecturer-classes')?.meta?.roles).toEqual(['LECTURER'])
    expect(menuFor('ADMIN', false).some((item) => item.path === '/admin/classes')).toBe(true)
    expect(menuFor('LECTURER', false).some((item) => item.path === '/lecturer/classes')).toBe(true)
  })

  it('chỉ hiện quyền tạo cho Lecturer', () => {
    expect(canCreateTopicPeriod('LECTURER')).toBe(true)
    expect(canCreateTopicPeriod('ADMIN')).toBe(false)
    expect(canCreateTopicPeriod('STUDENT')).toBe(false)
  })
})

describe('topic period presentation', () => {
  const now = new Date('2026-11-02T00:00:00Z')

  it('phân biệt chưa bắt đầu, đang nhận đăng ký, Locked và Closed', () => {
    expect(topicPeriodPhase(period(), now)).toBe('UPCOMING')
    expect(topicPeriodPhase(period({ isRegistrationOpen: true }), now)).toBe('REGISTRATION_OPEN')
    expect(topicPeriodPhase(period({ status: 'LOCKED' }), now)).toBe('LOCKED')
    expect(topicPeriodPhase(period({ status: 'CLOSED' }), now)).toBe('CLOSED')
  })

  it('hiển thị đúng ngữ cảnh Owner và membership', () => {
    expect(membershipLabel(period({ isOwner: true }))).toBe('Owner')
    expect(membershipLabel(period({ myMembershipStatus: 'JOINED' }))).toBe('Đang tham gia')
    expect(membershipLabel(period({ myMembershipStatus: 'LEFT' }))).toBe('Đã rời đợt')
    expect(membershipLabel(period())).toBe('Chưa tham gia')
  })
})

describe('join, leave and member permissions', () => {
  const open = period({ isRegistrationOpen: true })

  it('cho Lecturer/Student tham gia Public kể cả tài khoản chưa có khoa', () => {
    expect(joinAvailability(open, user())).toEqual({ visible: true, allowed: true, reason: null })
    expect(joinAvailability(open, user({ role: 'LECTURER' })).allowed).toBe(true)
  })

  it('không hiện tham gia cho Admin, Owner hoặc người đã Joined', () => {
    expect(joinAvailability(open, user({ role: 'ADMIN' })).visible).toBe(false)
    expect(joinAvailability(period({ ...open, isOwner: true }), user()).visible).toBe(false)
    expect(joinAvailability(period({ ...open, myMembershipStatus: 'JOINED' }), user()).visible).toBe(false)
  })

  it('nêu lý do khi sai khoa, hết chỗ hoặc không còn mở đăng ký', () => {
    const scoped = period({ ...open, isPublic: false, facultyId: 2 })
    expect(joinAvailability(scoped, user()).reason).toContain('đúng khoa')
    expect(joinAvailability(scoped, user({ facultyId: 3 })).allowed).toBe(false)
    expect(joinAvailability(scoped, user({ facultyId: 2 })).allowed).toBe(true)
    expect(joinAvailability(period({ ...open, remainingCapacity: 0 }), user()).reason).toContain('đủ số lượng')
    expect(joinAvailability(period({ isRegistrationOpen: false }), user()).reason).toContain('không nhận đăng ký')
  })

  it('cho thành viên rời cả khi Locked/Closed, trừ Owner', () => {
    expect(canLeaveTopicPeriod(period({ status: 'LOCKED', myMembershipStatus: 'JOINED' }), user())).toBe(true)
    expect(canLeaveTopicPeriod(period({ status: 'CLOSED', myMembershipStatus: 'JOINED' }), user())).toBe(true)
    expect(canLeaveTopicPeriod(period({ myMembershipStatus: 'JOINED', isOwner: true }), user())).toBe(false)
  })

  it('giới hạn tải danh sách và lọc Left đúng vai trò', () => {
    const joined = period({ myMembershipStatus: 'JOINED' })
    expect(canViewPeriodMembers(period(), 'STUDENT')).toBe(false)
    expect(canViewPeriodMembers(period(), 'ADMIN')).toBe(true)
    expect(canViewPeriodMembers(joined, 'STUDENT')).toBe(true)
    expect(canFilterLeftMembers(joined, 'STUDENT')).toBe(false)
    expect(canFilterLeftMembers(period({ isOwner: true }), 'LECTURER')).toBe(true)
    expect(canFilterLeftMembers(period(), 'ADMIN')).toBe(true)
  })
})

describe('owner period management', () => {
  it('chỉ Lecturer Owner thấy thao tác quản lý', () => {
    expect(ownerPeriodActions(period({ isOwner: true }), 'LECTURER').visible).toBe(true)
    expect(ownerPeriodActions(period({ isOwner: true }), 'ADMIN').visible).toBe(false)
    expect(ownerPeriodActions(period({ isOwner: false }), 'LECTURER').visible).toBe(false)
  })

  it('phân quyền thao tác theo Open, Locked và Closed hiệu lực', () => {
    const open = ownerPeriodActions(period({ isOwner: true, status: 'OPEN' }), 'LECTURER')
    expect(open).toMatchObject({ canEdit: true, canLock: true, canOpen: false, canClose: true, canChangeAllowProposal: true, canDelete: true })
    const locked = ownerPeriodActions(period({ isOwner: true, status: 'LOCKED' }), 'LECTURER')
    expect(locked).toMatchObject({ canEdit: true, canLock: false, canOpen: true, canClose: true, canChangeAllowProposal: true, canDelete: true })
    const closed = ownerPeriodActions(period({ isOwner: true, status: 'CLOSED' }), 'LECTURER')
    expect(closed).toMatchObject({ canEdit: false, canLock: false, canOpen: false, canClose: false, canChangeAllowProposal: false, canDelete: true })
  })

  it('kiểm tra MaxMember, thời gian và khóa StartDate sau khi bắt đầu', () => {
    const now = new Date('2026-11-05T00:00:00Z')
    const originalStart = '2026-11-04T00:00:00Z'
    expect(validateTopicPeriodUpdate({
      name: 'Đợt', description: '', maxMember: 1,
      startDate: new Date('2026-11-03T00:00:00Z'), endDate: new Date('2026-11-04T00:00:00Z'),
    }, 2, originalStart, now)).toMatchObject({
      maxMember: expect.any(String), startDate: expect.any(String), endDate: expect.any(String),
    })
    expect(validateTopicPeriodUpdate({
      name: 'Đợt', description: '', maxMember: 2,
      startDate: new Date(originalStart), endDate: new Date('2026-11-06T00:00:00Z'),
    }, 2, originalStart, now)).toEqual({})
  })

  it('giữ đúng thời điểm UTC khi tạo payload sửa', () => {
    const local = new Date(2026, 10, 5, 9, 15)
    expect(new Date(localDateToUtcIso(local)).getTime()).toBe(local.getTime())
  })

  it('hủy xác nhận không gọi mutation', async () => {
    const mutate = vi.fn()
    const ran = await confirmBeforeMutation(() => Promise.reject(new Error('cancel')), mutate)
    expect(ran).toBe(false)
    expect(mutate).not.toHaveBeenCalled()
  })

  it('nhận diện response của route cũ để không áp dụng', () => {
    expect(isCurrentPeriodResponse(1, 1)).toBe(true)
    expect(isCurrentPeriodResponse(1, 2)).toBe(false)
  })
})

describe('create form validation and time conversion', () => {
  it('chuyển Date giờ địa phương thành đúng thời điểm UTC', () => {
    const local = new Date(2026, 10, 2, 9, 30, 0)
    const iso = localDateToUtcIso(local)
    expect(iso.endsWith('Z')).toBe(true)
    expect(new Date(iso).getTime()).toBe(local.getTime())
  })

  it('kiểm tra tên, độ dài, MaxMember, thứ tự và hạn tương lai', () => {
    const now = new Date('2026-11-02T00:00:00Z')
    expect(validateTopicPeriodForm({ name: '', description: '', maxMember: 0, period: null }, now)).toMatchObject({
      name: expect.any(String), maxMember: expect.any(String), period: expect.any(String),
    })
    expect(validateTopicPeriodForm({
      name: 'A', description: '', maxMember: 1,
      period: [new Date('2026-11-04T00:00:00Z'), new Date('2026-11-03T00:00:00Z')],
    }, now).period).toContain('sau')
    expect(validateTopicPeriodForm({
      name: 'A', description: '', maxMember: 1,
      period: [new Date('2026-11-01T00:00:00Z'), new Date('2026-11-01T12:00:00Z')],
    }, now).period).toContain('tương lai')
    expect(validateTopicPeriodForm({
      name: 'Đợt hợp lệ', description: '', maxMember: 1,
      period: [new Date('2026-11-02T01:00:00Z'), new Date('2026-11-03T00:00:00Z')],
    }, now)).toEqual({})
  })
})
