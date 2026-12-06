import { onBeforeUnmount, onMounted, ref, type Ref } from 'vue'

/** Theo dõi media query (vd: màn hình nhỏ) để đổi bố cục responsive. */
export function useMediaQuery(query: string): Ref<boolean> {
  const supported = typeof window !== 'undefined' && typeof window.matchMedia === 'function'
  const matches = ref(supported ? window.matchMedia(query).matches : false)
  let mql: MediaQueryList | null = null
  const update = () => {
    matches.value = mql?.matches ?? false
  }

  onMounted(() => {
    if (!supported) return
    mql = window.matchMedia(query)
    update()
    mql.addEventListener('change', update)
  })
  onBeforeUnmount(() => mql?.removeEventListener('change', update))

  return matches
}
