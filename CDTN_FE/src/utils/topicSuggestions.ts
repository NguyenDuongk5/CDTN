import type { SubmitTopicProposalPayload, TopicSuggestion } from '@/api/types'

export interface SuggestionCriteriaValues {
  field: string
  technologies: string
  difficulty: '' | SubmitTopicProposalPayload['difficulty']
  initialIdea: string
  problemStatement: string
  additionalRequirements: string
}

export function toSuggestionRequest(values: SuggestionCriteriaValues) {
  const optional = (value: string) => value.trim() || null
  return {
    field: optional(values.field),
    technologies: optional(values.technologies),
    difficulty: values.difficulty || null,
    initialIdea: optional(values.initialIdea),
    problemStatement: optional(values.problemStatement),
    additionalRequirements: optional(values.additionalRequirements),
  }
}

export function hasSuggestionCriteria(values: SuggestionCriteriaValues): boolean {
  return [values.field, values.technologies, values.initialIdea, values.problemStatement, values.additionalRequirements]
    .some((value) => value.trim().length > 0)
}

/** Chuyển một gợi ý vào form để người dùng tiếp tục chỉnh sửa; không gửi Proposal. */
export function suggestionToProposal(suggestion: TopicSuggestion, field: string): {
  title: string
  description: string
  objective: string
  technologies: string
  field: string
  difficulty: TopicSuggestion['difficulty']
} {
  const functions = suggestion.expectedFunctions.map((item) => `- ${item}`).join('\n')
  const description = [
    suggestion.description.trim(),
    `Phạm vi:\n${suggestion.scope.trim()}`,
    `Chức năng dự kiến (tham khảo):\n${functions}`,
  ].filter(Boolean).join('\n\n')
  return {
    title: suggestion.title.trim(),
    description,
    objective: suggestion.objective.trim(),
    technologies: suggestion.technologies.join(', '),
    field: field.trim(),
    difficulty: suggestion.difficulty,
  }
}
