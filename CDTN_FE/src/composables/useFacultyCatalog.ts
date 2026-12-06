import { computed, ref } from 'vue'
import { adminApi } from '@/api/admin'
import { toApiError } from '@/api/errors'
import type { FacultyDto } from '@/api/types'

/** Danh mục khoa dùng chung cho các form Admin; lỗi tải được giữ riêng, không bị hiểu nhầm là danh sách rỗng. */
export function useFacultyCatalog() {
  const faculties = ref<FacultyDto[]>([])
  const loadingFaculties = ref(false)
  const facultyLoadError = ref<string | null>(null)
  let sequence = 0

  async function loadFaculties() {
    const current = ++sequence
    loadingFaculties.value = true
    facultyLoadError.value = null
    try {
      const result = await adminApi.listFaculties()
      if (current === sequence) faculties.value = result
    } catch (error) {
      if (current === sequence) {
        faculties.value = []
        facultyLoadError.value = toApiError(error).message
      }
    } finally {
      if (current === sequence) loadingFaculties.value = false
    }
  }

  return {
    faculties,
    loadingFaculties,
    facultyLoadError,
    hasFaculties: computed(() => faculties.value.length > 0),
    loadFaculties,
  }
}
