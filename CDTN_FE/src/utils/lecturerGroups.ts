import type { CreateGroupPayload, LecturerClassDto, LecturerGroupDto, GroupMemberDto } from '@/api/types'

export function canManageLecturerGroups(cls: Pick<LecturerClassDto, 'canManageGroups'>): boolean {
  return cls.canManageGroups === true
}

export function groupLeader(group: Pick<LecturerGroupDto, 'members'>): GroupMemberDto | undefined {
  return group.members.find((member) => member.role === 'LEADER')
}

export function canRemoveGroupMember(group: Pick<LecturerGroupDto, 'isActive'>, member: Pick<GroupMemberDto, 'role'>): boolean {
  return !(group.isActive && member.role === 'LEADER')
}

export function createGroupPayload(name: string, description: string, leaderLecturerId: number): CreateGroupPayload {
  return { name: name.trim(), description: description.trim() || null, leaderLecturerId }
}
