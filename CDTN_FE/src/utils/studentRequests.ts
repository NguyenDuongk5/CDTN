import type { SubmitTopicProposalPayload, TopicDifficulty } from '@/api/types'

export interface StudentProposalForm {
  title: string
  description: string
  objective: string
  technologies: string
  field: string
  difficulty: '' | TopicDifficulty
  studentNote: string
}

export function optionalText(value: string): string | null {
  const clean = value.trim()
  return clean.length ? clean : null
}

export function toProposalPayload(form: StudentProposalForm): SubmitTopicProposalPayload {
  return {
    title: form.title.trim(),
    description: form.description.trim(),
    objective: form.objective.trim(),
    technologies: optionalText(form.technologies),
    field: optionalText(form.field),
    difficulty: form.difficulty || null,
    studentNote: optionalText(form.studentNote),
  }
}
