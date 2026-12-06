import { reactive, ref } from 'vue'
import { studentApi } from '@/api/student'
import { toApiError } from '@/api/errors'
import type { ClassStatus, PagedResult, StudentClassDto, StudentClassListQuery } from '@/api/types'

export type StudentClassLoader = (query: StudentClassListQuery) => Promise<PagedResult<StudentClassDto>>

export function useStudentClassList(loader: StudentClassLoader = studentApi.listClasses) {
  const rows = ref<StudentClassDto[]>([])
  const total = ref(0)
  const loading = ref(false)
  const loadError = ref<string | null>(null)
  const query = reactive({ page: 1, pageSize: 10, keyword: '', status: '' as '' | ClassStatus })
  let sequence = 0

  async function load() {
    const request = ++sequence
    loading.value = true
    loadError.value = null
    try {
      const result = await loader({
        page: query.page,
        pageSize: query.pageSize,
        keyword: query.keyword.trim() || undefined,
        status: query.status || undefined,
      })
      if (request !== sequence) return
      rows.value = result.items
      total.value = result.total
    } catch (error) {
      if (request !== sequence) return
      rows.value = []
      total.value = 0
      loadError.value = toApiError(error).message
    } finally {
      if (request === sequence) loading.value = false
    }
  }

  function search() {
    query.page = 1
    return load()
  }

  return { rows, total, loading, loadError, query, load, search }
}
