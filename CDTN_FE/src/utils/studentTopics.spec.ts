import { describe, expect, it } from 'vitest'
import { legacyTopicValue, studentTopicRegistrationLabel, studentTopicTimeLabel } from './studentTopics'

describe('student topic display', () => {
  it('distinguishes locked from open configuration without claiming registration availability', () => {
    expect(studentTopicRegistrationLabel('LOCKED')).toBe('Đăng ký đã khóa')
    expect(studentTopicRegistrationLabel('OPEN')).toBe('Cấu hình đăng ký: Mở')
  })

  it('renders inherited class time and missing legacy values explicitly', () => {
    expect(studentTopicTimeLabel(null)).toBe('Theo lịch lớp')
    expect(legacyTopicValue(null)).toBe('Chưa cập nhật')
    expect(legacyTopicValue('  ')).toBe('Chưa cập nhật')
  })
})
