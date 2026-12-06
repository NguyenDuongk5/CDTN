<script setup lang="ts">
import { computed, reactive, watch } from 'vue'
import { useRouter } from 'vue-router'
import EmptyState from '@/components/EmptyState.vue'
import { useStudentRequests } from '@/composables/useStudentRequests'
import type { RequestStatus, RequestType, StudentRequestTrackingDto } from '@/api/types'
import { formatDateTime, REQUEST_STATUS_LABELS, REQUEST_STATUS_TAG, REQUEST_TYPE_LABELS } from '@/utils/labels'
import { studentRequestTitle } from '@/utils/studentRequestTracking'

const props = defineProps<{ classId: string }>()
const classKey = computed(() => Number(props.classId))
const router = useRouter()
const requests = reactive(useStudentRequests())

watch(classKey, () => {
  requests.clear()
  requests.query.page = 1
  void requests.load(classKey.value)
}, { immediate: true })

function open(request: StudentRequestTrackingDto) {
  void router.push({ name: 'student-request-detail', params: { classId: classKey.value, requestId: request.id } })
}

function requestTitle(row: unknown) {
  return studentRequestTitle(row as StudentRequestTrackingDto)
}
</script>

<template>
  <div>
    <div class="page-header">
      <div><h1>Yêu cầu của tôi</h1><p>Theo dõi đăng ký và đề xuất chủ đề trong lớp.</p></div>
      <RouterLink :to="{ name: 'student-class-detail', params: { id: classKey } }">← Quay lại lớp</RouterLink>
    </div>
    <section class="app-card">
      <el-alert v-if="requests.loadError" type="error" show-icon :closable="false" :title="requests.loadError" class="mb">
        <el-button v-if="!requests.unavailable" size="small" @click="requests.load(classKey)">Thử lại</el-button>
        <RouterLink v-else :to="{ name: 'student-classes' }">Về danh sách lớp</RouterLink>
      </el-alert>
      <el-table v-loading="requests.loading" :data="requests.rows" row-key="id" stripe @row-click="open">
        <template #empty><EmptyState v-if="!requests.loadError" title="Bạn chưa gửi yêu cầu nào trong lớp này" /></template>
        <el-table-column label="Chủ đề / đề xuất" min-width="260"><template #default="{ row }"><strong>{{ requestTitle(row) }}</strong></template></el-table-column>
        <el-table-column label="Loại" width="170"><template #default="{ row }">{{ REQUEST_TYPE_LABELS[row.type as RequestType] }}</template></el-table-column>
        <el-table-column prop="lecturerGroupName" label="Nhóm giảng viên" min-width="190" />
        <el-table-column label="Ngày gửi" width="165"><template #default="{ row }">{{ formatDateTime(row.createdAt) }}</template></el-table-column>
        <el-table-column label="Trạng thái" width="135"><template #default="{ row }"><el-tag :type="REQUEST_STATUS_TAG[row.status as RequestStatus]">{{ REQUEST_STATUS_LABELS[row.status as RequestStatus] }}</el-tag></template></el-table-column>
      </el-table>
      <el-pagination v-if="requests.total > 0" v-model:current-page="requests.query.page" v-model:page-size="requests.query.pageSize"
        class="pager" background layout="total, sizes, prev, pager, next" :page-sizes="[10, 20, 50]" :total="requests.total"
        @current-change="requests.load(classKey)" @size-change="requests.query.page = 1; requests.load(classKey)" />
    </section>
  </div>
</template>

<style scoped>
.mb { margin-bottom: 16px; }
.pager { margin-top: 16px; justify-content: flex-end; flex-wrap: wrap; }
:deep(.el-table__row) { cursor: pointer; }
</style>
