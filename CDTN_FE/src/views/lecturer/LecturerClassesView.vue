<script setup lang="ts">
import { reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { Search } from '@element-plus/icons-vue'
import { lecturerApi } from '@/api/lecturer'
import { toApiError } from '@/api/errors'
import type { ClassStatus, LecturerClassDto, LecturerGroupRole } from '@/api/types'
import { CLASS_STATUS_LABELS, CLASS_STATUS_TAG, GROUP_ROLE_LABELS, formatDateTime } from '@/utils/labels'
import EmptyState from '@/components/EmptyState.vue'
import { facultyLabel } from '@/utils/faculties'

const router = useRouter()

const rows = ref<LecturerClassDto[]>([])
const total = ref(0)
const loading = ref(false)
const loadError = ref<string | null>(null)
const query = reactive({ page: 1, pageSize: 10, keyword: '', status: '' as '' | ClassStatus })
let seq = 0

async function load() {
  const my = ++seq
  loading.value = true
  loadError.value = null
  try {
    const res = await lecturerApi.listClasses({
      page: query.page,
      pageSize: query.pageSize,
      keyword: query.keyword.trim() || undefined,
      status: query.status || undefined,
    })
    if (my !== seq) return
    rows.value = res.items
    total.value = res.total
  } catch (e) {
    if (my === seq) loadError.value = toApiError(e).message
  } finally {
    if (my === seq) loading.value = false
  }
}

function search() {
  query.page = 1
  void load()
}

function open(row: unknown) {
  void router.push({ name: 'lecturer-class-detail', params: { id: (row as LecturerClassDto).id } })
}

void load()
</script>

<template>
  <div>
    <div class="page-header">
      <h1>Lớp của tôi</h1>
      <p>Các lớp chuyên đề bạn phụ trách chính hoặc được phân công vào nhóm giảng viên.</p>
    </div>

    <section class="app-card">
      <div class="toolbar">
        <el-input v-model="query.keyword" clearable :prefix-icon="Search" class="toolbar__search"
          placeholder="Tìm theo mã, tên, học kỳ, năm học" @keyup.enter="search" @clear="search" />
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
          <el-table-column label="Khoa" min-width="170"><template #default="{ row }">{{ facultyLabel(row as LecturerClassDto) }}</template></el-table-column>
          <template #empty>
            <EmptyState v-if="!loadError"
              :title="query.keyword || query.status ? 'Không có kết quả phù hợp' : 'Bạn chưa được phân công vào lớp nào'"
              :description="query.keyword || query.status ? undefined : 'Quản trị viên sẽ phân công bạn làm giảng viên phụ trách chính, hoặc giảng viên phụ trách chính sẽ thêm bạn vào một nhóm giảng viên.'" />
          </template>
          <el-table-column prop="code" label="Mã lớp" min-width="100" />
          <el-table-column prop="name" label="Tên lớp" min-width="190" />
          <el-table-column label="Học kỳ" min-width="140">
            <template #default="{ row }">{{ row.semester }} · {{ row.academicYear }}</template>
          </el-table-column>
          <el-table-column label="Vai trò của tôi" min-width="200">
            <template #default="{ row }">
              <el-tag v-if="row.isMainLecturer" type="danger" effect="light">Giảng viên phụ trách chính</el-tag>
              <el-tag v-for="g in row.myGroups" :key="g.groupId" effect="plain" class="tag">
                {{ g.name }} · {{ GROUP_ROLE_LABELS[g.role as LecturerGroupRole] }}
              </el-tag>
            </template>
          </el-table-column>
          <el-table-column label="Nhóm GV" width="90" align="center"><template #default="{ row }">{{ row.groupCount }}</template></el-table-column>
          <el-table-column label="Chủ đề" width="90" align="center"><template #default="{ row }">{{ row.topicCount }}</template></el-table-column>
          <el-table-column label="Sinh viên" width="100" align="center"><template #default="{ row }">{{ row.studentCount }}</template></el-table-column>
          <el-table-column label="Hạn đăng ký" min-width="150"><template #default="{ row }">{{ formatDateTime(row.registrationEnd) }}</template></el-table-column>
          <el-table-column label="Trạng thái" width="110">
            <template #default="{ row }">
              <el-tag :type="CLASS_STATUS_TAG[row.status as ClassStatus]" effect="light">{{ CLASS_STATUS_LABELS[row.status as ClassStatus] }}</el-tag>
            </template>
          </el-table-column>
        </el-table>
      </div>
      <div v-if="rows.length" class="mobile-card-list">
        <article v-for="row in rows" :key="row.id" class="mobile-data-card" @click="open(row)">
          <div class="mobile-data-card__top"><strong>{{ row.code }}</strong><el-tag :type="CLASS_STATUS_TAG[row.status as ClassStatus]" size="small">{{ CLASS_STATUS_LABELS[row.status as ClassStatus] }}</el-tag></div>
          <h3>{{ row.name }}</h3><p>{{ row.semester }} · {{ row.academicYear }}</p>
          <div class="role-list"><el-tag v-if="row.isMainLecturer" type="danger" size="small">Phụ trách chính</el-tag><el-tag v-for="g in row.myGroups" :key="g.groupId" size="small" effect="plain">{{ g.name }}</el-tag></div>
          <dl><div><dt>Nhóm sinh viên</dt><dd>{{ row.studentCount }}</dd></div><div><dt>Chủ đề</dt><dd>{{ row.topicCount }}</dd></div></dl>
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
.mobile-data-card__top { display: flex; justify-content: space-between; align-items: center; color: var(--app-primary); }
.mobile-data-card h3 { margin: 10px 0 4px; color: var(--app-text); font-size: 16px; }.mobile-data-card p { margin: 0 0 12px; color: var(--app-text-muted); }.role-list { display: flex; flex-wrap: wrap; gap: 6px; margin-bottom: 12px; }
.mobile-data-card dl { display: flex; gap: 24px; margin: 0 0 8px; }.mobile-data-card dt { color: var(--app-text-muted); font-size: 11px; text-transform: uppercase; }.mobile-data-card dd { margin: 2px 0 0; color: var(--app-text); }
.pager { margin-top: 16px; justify-content: flex-end; flex-wrap: wrap; }
.mb { margin-bottom: 16px; }
.tag { margin: 2px 4px 2px 0; }
@media (max-width: 767px) { .toolbar__status { width: 100%; }.table-wrap { display: none; }.mobile-card-list { display: block; } }
</style>
