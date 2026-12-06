import { describe, expect, it } from 'vitest'
import { routes } from './index'

describe('student catalog routes', () => {
  it('keeps group and topic pages behind the STUDENT role guard', () => {
    const root = routes.find((route) => route.path === '/')
    const names = ['student-group-topics', 'student-topic-detail', 'student-requests', 'student-request-detail', 'student-my-group', 'student-invitations']
    for (const name of names) {
      const route = root?.children?.find((child) => child.name === name)
      expect(route).toBeDefined()
      expect(route?.meta?.roles).toEqual(['STUDENT'])
    }
  })
})
