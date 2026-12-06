import { reactive, ref } from 'vue'
import { topicPeriodApi } from '@/api/topicPeriods'
import { toApiError } from '@/api/errors'
import type { PagedResult, PeriodMemberDto, PeriodMemberListQuery, PeriodMemberStatus } from '@/api/types'

type MemberLoader = (id: number, query: PeriodMemberListQuery) => Promise<PagedResult<PeriodMemberDto>>

export function usePeriodMembers(
  onForbidden: () => void | Promise<void>,
  loadMembers: MemberLoader = topicPeriodApi.members,
) {
  const rows = ref<PeriodMemberDto[]>([])
  const total = ref(0)
  const loading = ref(false)
  const error = ref<string | null>(null)
  const query = reactive({ page: 1, pageSize: 10, status: 'JOINED' as PeriodMemberStatus })
  let periodId: number | null = null
  let generation = 0

  function clearData() {
    rows.value = []
    total.value = 0
    error.value = null
  }

  function reset(id: number | null) {
    generation++
    periodId = id
    query.page = 1
    query.status = 'JOINED'
    loading.value = false
    clearData()
  }

  async function load() {
    if (periodId === null) return
    const requestGeneration = ++generation
    const requestedId = periodId
    loading.value = true
    error.value = null
    try {
      const result = await loadMembers(requestedId, { ...query })
      if (requestGeneration !== generation || requestedId !== periodId) return
      rows.value = result.items
      total.value = result.total
    } catch (raw) {
      if (requestGeneration !== generation || requestedId !== periodId) return
      const apiError = toApiError(raw)
      clearData()
      if (apiError.status === 403) await onForbidden()
      else error.value = apiError.message
    } finally {
      if (requestGeneration === generation && requestedId === periodId) loading.value = false
    }
  }

  async function setStatus(status: PeriodMemberStatus) {
    generation++
    query.status = status
    query.page = 1
    clearData()
    await load()
  }

  async function setPage(page: number) {
    query.page = page
    await load()
  }

  return { rows, total, loading, error, query, reset, load, setStatus, setPage }
}
