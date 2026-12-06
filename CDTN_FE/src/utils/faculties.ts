import type { AccountBase } from '@/api/types'
import type { ApiError } from '@/api/errors'

export const UNASSIGNED_FACULTY_LABEL = 'Chưa cập nhật'

export function facultyLabel(account: Pick<AccountBase, 'facultyCode' | 'facultyName'>): string {
  if (!account.facultyCode || !account.facultyName) return UNASSIGNED_FACULTY_LABEL
  return `${account.facultyCode} — ${account.facultyName}`
}

export function facultyFieldErrors(error: ApiError): { code: string; name: string } {
  return {
    code: error.fieldError('code') ?? '',
    name: error.fieldError('name') ?? '',
  }
}

export function isFacultySelected(value: number | null): value is number {
  return typeof value === 'number' && Number.isInteger(value) && value > 0
}
