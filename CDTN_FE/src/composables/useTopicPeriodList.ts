import { computed, reactive, ref } from 'vue'
import { topicPeriodApi } from '@/api/topicPeriods'
import { toApiError } from '@/api/errors'
import type { PagedResult, TopicPeriodDto, TopicPeriodListQuery } from '@/api/types'

type Loader = (query: TopicPeriodListQuery) => Promise<PagedResult<TopicPeriodDto>>

export function useTopicPeriodList(loader: Loader = topicPeriodApi.list) {
  const rows = ref<TopicPeriodDto[]>([])
  const total = ref(0)
  const loading = ref(false)
  const loadError = ref<string | null>(null)
  const query = reactive({ page: 1, pageSize: 10 })
  const isEmpty = computed(() => !loading.value && !loadError.value && rows.value.length === 0)
  let sequence = 0

  async function load() {
    const current = ++sequence
    loading.value = true
    loadError.value = null
    try {
      const result = await loader({ page: query.page, pageSize: query.pageSize })
      if (current !== sequence) return
      rows.value = result.items
      total.value = result.total
    } catch (error) {
      if (current === sequence) {
        rows.value = []
        total.value = 0
        loadError.value = toApiError(error).message
      }
    } finally {
      if (current === sequence) loading.value = false
    }
  }

  return { rows, total, loading, loadError, query, isEmpty, load }
}
