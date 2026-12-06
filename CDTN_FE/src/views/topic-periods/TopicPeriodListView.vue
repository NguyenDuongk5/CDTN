<script setup lang="ts">
import { useRouter } from 'vue-router'
import { Plus, View } from '@element-plus/icons-vue'
import type { TopicPeriodDto } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { useTopicPeriodList } from '@/composables/useTopicPeriodList'
import { formatDateTime } from '@/utils/labels'
import {
  TOPIC_PERIOD_PHASE_LABELS,
  TOPIC_PERIOD_PHASE_TAG,
  canCreateTopicPeriod,
  topicPeriodPhase,
} from '@/utils/topicPeriods'
import EmptyState from '@/components/EmptyState.vue'

const auth = useAuthStore()
const router = useRouter()
const { rows, total, loading, loadError, query, isEmpty, load } = useTopicPeriodList()

function scopeLabel(row: TopicPeriodDto): string {
  if (row.isPublic) return 'Công khai'
  return row.facultyCode && row.facultyName ? `${row.facultyCode} — ${row.facultyName}` : row.facultyName ?? 'Theo khoa'
}

function asPeriod(row: unknown): TopicPeriodDto {
  return row as TopicPeriodDto
}

function openDetail(raw: unknown) {
  const row = asPeriod(raw)
  void router.push({ name: 'topic-period-detail', params: { id: row.id } })
}

void load()
</script>

<template>
  <div>
    <div class="page-header head">
      <div>
        <h1>Đợt đăng ký đề tài</h1>
        <p>Các đợt đăng ký công khai và theo khoa hiện có trong hệ thống.</p>
      </div>
      <RouterLink v-if="canCreateTopicPeriod(auth.role)" :to="{ name: 'topic-period-create' }">
        <el-button type="primary" :icon="Plus">Tạo đợt</el-button>
      </RouterLink>
    </div>

    <section class="app-card">
      <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError" class="mb">
        <el-button size="small" @click="load">Thử lại</el-button>
      </el-alert>

      <div class="table-wrap">
        <el-table v-loading="loading" :data="rows" row-key="id" stripe @row-click="openDetail">
          <template #empty>
            <EmptyState v-if="isEmpty" title="Chưa có đợt đăng ký đề tài"
              description="Giảng viên có thể tạo đợt đăng ký đầu tiên." />
          </template>
          <el-table-column prop="name" label="Tên đợt" min-width="220" />
          <el-table-column prop="ownerName" label="Owner" min-width="170" />
          <el-table-column label="Phạm vi" min-width="210">
            <template #default="{ row }">{{ scopeLabel(asPeriod(row)) }}</template>
          </el-table-column>
          <el-table-column label="Sức chứa" width="120" align="center">
            <template #default="{ row }">{{ row.joinedMemberCount }}/{{ row.maxMember }}</template>
          </el-table-column>
          <el-table-column label="Thời gian" min-width="190">
            <template #default="{ row }">
              <div>{{ formatDateTime(row.startDate) }}</div>
              <div class="text-muted">đến {{ formatDateTime(row.endDate) }}</div>
            </template>
          </el-table-column>
          <el-table-column label="Trạng thái" width="160">
            <template #default="{ row }">
              <el-tag :type="TOPIC_PERIOD_PHASE_TAG[topicPeriodPhase(asPeriod(row))]" effect="light">
                {{ TOPIC_PERIOD_PHASE_LABELS[topicPeriodPhase(asPeriod(row))] }}
              </el-tag>
            </template>
          </el-table-column>
          <el-table-column label="" width="80" fixed="right">
            <template #default="{ row }">
              <el-button link type="primary" :icon="View" aria-label="Xem chi tiết" @click.stop="openDetail(asPeriod(row))" />
            </template>
          </el-table-column>
        </el-table>
      </div>

      <el-pagination v-if="total > 0" v-model:current-page="query.page" v-model:page-size="query.pageSize"
        class="pager" background layout="total, sizes, prev, pager, next" :page-sizes="[10, 20, 50]"
        :total="total" @current-change="load" @size-change="query.page = 1; load()" />
    </section>
  </div>
</template>

<style scoped>
.head { display: flex; align-items: flex-start; justify-content: space-between; gap: 16px; }
.table-wrap { overflow-x: auto; }
.table-wrap :deep(.el-table__row) { cursor: pointer; }
.pager { margin-top: 16px; justify-content: flex-end; flex-wrap: wrap; }
.mb { margin-bottom: 16px; }
@media (max-width: 600px) { .head { flex-direction: column; } }
</style>
