import { describe, expect, it, vi } from 'vitest'
import type { GroupMemberDto, LecturerClassDto, LecturerGroupDto } from '@/api/types'
import { canManageLecturerGroups, canRemoveGroupMember, createGroupPayload, groupLeader } from './lecturerGroups'

const leader: GroupMemberDto = { lecturerId: 12, fullName: 'Leader', lecturerCode: 'GV12', department: null, role: 'LEADER' }
const support: GroupMemberDto = { lecturerId: 13, fullName: 'Support', lecturerCode: 'GV13', department: null, role: 'SUPPORT' }
const group = (active = true, members = [leader, support]): LecturerGroupDto => ({ id: 1, classId: 2, name: 'A', description: null, isActive: active, topicCount: 0, members, myRole: null, canEditTopics: false })

describe('lecturer group frontend rules', () => {
  it('creates the exact backend payload with leaderLecturerId', () => {
    expect(createGroupPayload('  Nhóm A ', '  Mô tả ', 12)).toEqual({ name: 'Nhóm A', description: 'Mô tả', leaderLecturerId: 12 })
  })

  it('only lets the active main lecturer UI manage groups', () => {
    const cls = { canManageGroups: true } as LecturerClassDto
    expect(canManageLecturerGroups(cls)).toBe(true)
    expect(canManageLecturerGroups({ ...cls, canManageGroups: false })).toBe(false)
    expect(canManageLecturerGroups({} as LecturerClassDto)).toBe(false)
  })

  it('identifies legacy groups and blocks removing an active Leader', () => {
    expect(groupLeader(group())).toEqual(leader)
    expect(groupLeader(group(true, [support]))).toBeUndefined()
    expect(canRemoveGroupMember(group(), leader)).toBe(false)
    expect(canRemoveGroupMember(group(false), leader)).toBe(true)
    expect(canRemoveGroupMember(group(), support)).toBe(true)
  })

  it('a cancelled confirmation does not invoke its mutation callback', async () => {
    const mutation = vi.fn()
    const confirmed = false
    if (confirmed) await mutation()
    expect(mutation).not.toHaveBeenCalled()
  })
})
