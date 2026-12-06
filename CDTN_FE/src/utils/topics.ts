import type { LecturerGroupDto, TopicPayload, TopicRegistrationStatus } from '@/api/types'

export interface TopicFormValues {
  code: string
  title: string
  description: string
  objective: string
  requirements: string
  expectedOutput: string
  technologies: string
  field: string
  difficulty: TopicPayload['difficulty']
  supervisorLecturerId: number | null
  maxMember: number | null
  registrationStart: Date | null
  registrationEnd: Date | null
  registrationStatus: TopicRegistrationStatus | null
}

const nullableText = (value: string): string | null => value.trim() || null

export function parseOptionalDate(value: string | null): Date | null {
  if (!value) return null
  const parsed = new Date(value)
  return Number.isNaN(parsed.getTime()) ? null : parsed
}

export function validateTopicDates(start: Date | null, end: Date | null): string | null {
  if (start && end && start.getTime() >= end.getTime()) return 'Thời điểm kết thúc phải sau thời điểm bắt đầu.'
  return null
}

/** Không tự suy quyền từ vai trò; chỉ tin capability theo từng nhóm do backend trả về. */
export function canEditTopicsInGroup(group: LecturerGroupDto): boolean {
  return group.isActive && group.canEditTopics === true
}

export function toTopicPayload(form: TopicFormValues): TopicPayload {
  return {
    code: form.code.trim().toUpperCase(),
    title: form.title.trim(),
    description: form.description.trim(),
    objective: form.objective.trim(),
    requirements: nullableText(form.requirements),
    expectedOutput: nullableText(form.expectedOutput),
    technologies: nullableText(form.technologies),
    field: nullableText(form.field),
    difficulty: form.difficulty,
    supervisorLecturerId: form.supervisorLecturerId!,
    maxMember: form.maxMember!,
    registrationStart: form.registrationStart?.toISOString() ?? null,
    registrationEnd: form.registrationEnd?.toISOString() ?? null,
    registrationStatus: form.registrationStatus!,
  }
}
