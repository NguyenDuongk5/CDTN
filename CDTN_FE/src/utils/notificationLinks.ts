import type { Router } from 'vue-router'

export function resolveInternalNotificationLink(link: string | null | undefined, router: Router): string | null {
  if (!link || !link.startsWith('/') || link.startsWith('//')) return null
  try {
    const url = new URL(link, window.location.origin)
    if (url.origin !== window.location.origin) return null
    const target = `${url.pathname}${url.search}${url.hash}`
    const resolved = router.resolve(target)
    return resolved.matched.length > 0 ? target : null
  } catch {
    return null
  }
}
