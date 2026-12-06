import { ref } from 'vue'
import { lecturerApi } from '@/api/lecturer'
import { toApiError } from '@/api/errors'
import type { LecturerLookupDto } from '@/api/types'

export type LecturerLookupLoader = typeof lecturerApi.lookupLecturers

export function useLecturerLookup(loader: LecturerLookupLoader = lecturerApi.lookupLecturers) {
  const options = ref<LecturerLookupDto[]>([])
  const loading = ref(false)
  const error = ref<string | null>(null)
  let sequence = 0

  async function search(classId: number, groupId: number | undefined, keyword = '') {
    const request = ++sequence
    loading.value = true
    error.value = null
    try {
      const result = await loader(classId, groupId, keyword)
      if (request === sequence) options.value = result
    } catch (reason) {
      if (request !== sequence) return
      options.value = []
      error.value = toApiError(reason).message
    } finally {
      if (request === sequence) loading.value = false
    }
  }

  function clear() {
    sequence++
    options.value = []
    error.value = null
    loading.value = false
  }

  return { options, loading, error, search, clear }
}
