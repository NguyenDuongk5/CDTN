<script setup lang="ts">
import { useRouter } from 'vue-router'
import { Search } from '@element-plus/icons-vue'
import type { ClassStatus, StudentClassDto } from '@/api/types'
import { CLASS_STATUS_LABELS, CLASS_STATUS_TAG, formatDateTime } from '@/utils/labels'
import { facultyLabel } from '@/utils/faculties'
import EmptyState from '@/components/EmptyState.vue'
import { useStudentClassList } from '@/composables/useStudentClassList'

const router = useRouter()
const { rows, total, loading, loadError, query, load, search } = useStudentClassList()

function open(row: StudentClassDto) {
  void router.push({ name: 'student-class-detail', params: { id: row.id } })
}

void load()
</script>

<template>
  <div>
    <div class="page-header">
      <h1>Lớp của tôi</h1>
      <p>Các lớp chuyên đề mà bạn đã được quản trị viên cấp quyền truy cập.</p>
    </div>
    <section class="app-card">
      <div class="toolbar">
        <el-input v-model="query.keyword" clearable :prefix-icon="Search" class="toolbar__search"
          placeholder="Tìm theo mã hoặc tên lớp" @keyup.enter="search" @clear="search" />
        <el-select v-model="query.status" clearable placeholder="Tất cả trạng thái" class="toolbar__status" @change="search">
          <el-option v-for="(label, key) in CLASS_STATUS_LABELS" :key="key" :label="label" :value="key" />
        </el-select>
        <el-button @click="search">Tìm kiếm</el-button>
      </div>
      <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError" class="mb">
        <el-button size="small" @click="load">Thử lại</el-button>
      </el-alert>
      <div class="table-wrap">
        <el-table v-loading="loading" :data="rows" row-key="id" stripe @row-click="open">
          <template #empty><EmptyState v-if="!loadError" :title="query.keyword || query.status ? 'Không có kết quả phù hợp' : 'Bạn chưa được thêm vào lớp nào'" /></template>
          <el-table-column prop="code" label="Mã lớp" min-width="110" />
          <el-table-column prop="name" label="Tên lớp" min-width="190" />
          <el-table-column label="Khoa" min-width="170"><template #default="{ row }">{{ facultyLabel(row as StudentClassDto) }}</template></el-table-column>
          <el-table-column label="Giảng viên chính" min-width="170"><template #default="{ row }">{{ row.mainLecturerName ?? 'Chưa phân công' }}</template></el-table-column>
          <el-table-column label="Học kỳ" min-width="140"><template #default="{ row }">{{ row.semester }} · {{ row.academicYear }}</template></el-table-column>
          <el-table-column label="Hạn đăng ký" min-width="150"><template #default="{ row }">{{ formatDateTime(row.registrationEnd) }}</template></el-table-column>
          <el-table-column label="Trạng thái" width="110"><template #default="{ row }"><el-tag :type="CLASS_STATUS_TAG[row.status as ClassStatus]">{{ CLASS_STATUS_LABELS[row.status as ClassStatus] }}</el-tag></template></el-table-column>
        </el-table>
      </div>
      <div v-if="rows.length" class="mobile-card-list">
        <article v-for="row in rows" :key="row.id" class="mobile-data-card" @click="open(row)">
          <div class="mobile-data-card__top"><strong>{{ row.code }}</strong><el-tag :type="CLASS_STATUS_TAG[row.status as ClassStatus]" size="small">{{ CLASS_STATUS_LABELS[row.status as ClassStatus] }}</el-tag></div>
          <h3>{{ row.name }}</h3>
          <p>{{ facultyLabel(row as StudentClassDto) }}</p>
          <dl><div><dt>Giảng viên</dt><dd>{{ row.mainLecturerName ?? 'Chưa phân công' }}</dd></div><div><dt>Học kỳ</dt><dd>{{ row.semester }} · {{ row.academicYear }}</dd></div></dl>
          <el-button link type="primary" @click.stop="open(row)">Xem chi tiết</el-button>
        </article>
      </div>
      <el-pagination v-if="total > 0" v-model:current-page="query.page" v-model:page-size="query.pageSize" class="pager"
        background layout="total, sizes, prev, pager, next" :page-sizes="[10, 20, 50]" :total="total"
        @current-change="load" @size-change="search" />
    </section>
  </div>
</template>

<style scoped>
.toolbar { display: flex; flex-wrap: wrap; gap: 10px; margin-bottom: 16px; }
.toolbar__search { flex: 1 1 260px; max-width: 380px; }
.toolbar__status { width: 180px; }
.table-wrap { overflow-x: auto; }
.table-wrap :deep(.el-table__row) { cursor: pointer; }
.mobile-card-list { display: none; }
.mobile-data-card { padding: 16px; border: 1px solid var(--app-border); border-radius: 12px; background: var(--app-surface); box-shadow: var(--app-shadow); cursor: pointer; }
.mobile-data-card + .mobile-data-card { margin-top: 10px; }
.mobile-data-card__top { display: flex; justify-content: space-between; align-items: center; gap: 8px; color: var(--app-primary); }
.mobile-data-card h3 { margin: 10px 0 4px; color: var(--app-text); font-size: 16px; }
.mobile-data-card p { margin: 0 0 12px; color: var(--app-text-muted); }
.mobile-data-card dl { display: grid; gap: 8px; margin: 0 0 8px; }
.mobile-data-card dt { color: var(--app-text-muted); font-size: 11px; text-transform: uppercase; }
.mobile-data-card dd { margin: 2px 0 0; color: var(--app-text); }
.pager { margin-top: 16px; justify-content: flex-end; flex-wrap: wrap; }
.mb { margin-bottom: 16px; }
@media (max-width: 767px) { .toolbar__status { width: 100%; }.table-wrap { display: none; }.mobile-card-list { display: block; } }
</style>
