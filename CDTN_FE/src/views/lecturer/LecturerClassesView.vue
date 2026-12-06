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
.pager { margin-top: 16px; justify-content: flex-end; flex-wrap: wrap; }
.mb { margin-bottom: 16px; }
.tag { margin: 2px 4px 2px 0; }
@media (max-width: 600px) { .toolbar__status { width: 100%; } }
</style>
