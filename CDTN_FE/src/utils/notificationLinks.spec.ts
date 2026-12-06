import { describe, expect, it } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { resolveInternalNotificationLink } from './notificationLinks'

const router = createRouter({
  history: createMemoryHistory(),
  routes: [
    { path: '/notifications', component: { template: '<div />' } },
    { path: '/student/classes/:id', component: { template: '<div />' } },
  ],
})

describe('notification links', () => {
  it('accepts only matched internal application routes', () => {
    expect(resolveInternalNotificationLink('/student/classes/4?tab=group', router)).toBe('/student/classes/4?tab=group')
    expect(resolveInternalNotificationLink('/missing', router)).toBeNull()
    expect(resolveInternalNotificationLink('https://example.com', router)).toBeNull()
    expect(resolveInternalNotificationLink('//example.com/path', router)).toBeNull()
  })

  it('supports notifications without a link', () => {
    expect(resolveInternalNotificationLink(null, router)).toBeNull()
  })
})
