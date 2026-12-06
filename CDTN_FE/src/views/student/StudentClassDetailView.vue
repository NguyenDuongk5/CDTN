<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { Search } from '@element-plus/icons-vue'
import { studentApi } from '@/api/student'
import { toApiError } from '@/api/errors'
import type { ApprovalPolicy, ClassStatus, StudentClassDto } from '@/api/types'
import { APPROVAL_POLICY_LABELS, CLASS_STATUS_LABELS, CLASS_STATUS_TAG, formatDateTime } from '@/utils/labels'
import { facultyLabel } from '@/utils/faculties'
import EmptyState from '@/components/EmptyState.vue'
import { useStudentLecturerGroups } from '@/composables/useStudentLecturerGroups'

const props = defineProps<{ id: string }>()
const classId = computed(() => Number(props.id))
const router = useRouter()
const cls = ref<StudentClassDto | null>(null)
const loading = ref(false)
const loadError = ref<string | null>(null)
const accessRevoked = ref(false)
let sequence = 0
const groups = reactive(useStudentLecturerGroups())

async function load() {
  const request = ++sequence
  cls.value = null
  loading.value = true
  loadError.value = null
  accessRevoked.value = false
  try {
    const result = await studentApi.getClass(classId.value)
    if (request === sequence) {
      cls.value = result
      await groups.load(classId.value)
    }
  } catch (error) {
    if (request !== sequence) return
    const apiError = toApiError(error)
    accessRevoked.value = apiError.status === 404
    loadError.value = apiError.status === 404
      ? 'Không tìm thấy lớp hoặc quyền truy cập của bạn đã bị thu hồi.'
      : apiError.message
  } finally {
    if (request === sequence) loading.value = false
  }
}

watch(classId, () => {
  groups.clear()
  groups.query.page = 1
  groups.query.keyword = ''
  void load()
}, { immediate: true })

function openGroup(groupId: number) {
  void router.push({ name: 'student-group-topics', params: { classId: classId.value, groupId } })
}
</script>

<template>
  <div>
    <div class="page-header"><h1>Chi tiết lớp chuyên đề</h1><div class="header-actions"><RouterLink :to="{ name: 'student-requests', params: { classId } }">Yêu cầu của tôi</RouterLink><RouterLink :to="{ name: 'student-classes' }">← Quay lại danh sách</RouterLink></div></div>
    <div class="quick-links"><RouterLink :to="{ name: 'student-my-group', params: { classId } }">Nhóm của tôi</RouterLink></div>
    <section class="app-card" v-loading="loading">
      <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError">
        <el-button v-if="!accessRevoked" size="small" @click="load">Thử lại</el-button>
        <RouterLink v-else :to="{ name: 'student-classes' }">Về danh sách lớp</RouterLink>
      </el-alert>
      <template v-else-if="cls">
        <div class="title-row">
          <div><h2>{{ cls.code }} · {{ cls.name }}</h2><p class="text-muted">{{ cls.semester }} · {{ cls.academicYear }}</p></div>
          <el-tag :type="CLASS_STATUS_TAG[cls.status as ClassStatus]">{{ CLASS_STATUS_LABELS[cls.status as ClassStatus] }}</el-tag>
        </div>
        <el-descriptions :column="2" border class="desc">
          <el-descriptions-item label="Khoa">{{ facultyLabel(cls) }}</el-descriptions-item>
          <el-descriptions-item label="Giảng viên chính">{{ cls.mainLecturerName ?? 'Chưa phân công' }}</el-descriptions-item>
          <el-descriptions-item label="Bắt đầu đăng ký">{{ formatDateTime(cls.registrationStart) }}</el-descriptions-item>
          <el-descriptions-item label="Hạn đăng ký">{{ formatDateTime(cls.registrationEnd) }}</el-descriptions-item>
          <el-descriptions-item label="Thành viên mỗi nhóm">{{ cls.minGroupSize }} – {{ cls.maxGroupSize }}</el-descriptions-item>
          <el-descriptions-item label="Đề xuất chủ đề">{{ cls.allowProposal ? 'Cho phép' : 'Không cho phép' }}</el-descriptions-item>
          <el-descriptions-item label="Quyền duyệt" :span="2">{{ APPROVAL_POLICY_LABELS[cls.approvalPolicy as ApprovalPolicy] }}</el-descriptions-item>
          <el-descriptions-item v-if="cls.description" label="Mô tả" :span="2">{{ cls.description }}</el-descriptions-item>
        </el-descriptions>
      </template>
    </section>
    <section v-if="cls" class="app-card groups-card">
      <div class="section-head"><div><h2>Nhóm giảng viên</h2><p class="text-muted">Chọn nhóm giảng viên để xem các chủ đề đã công bố.</p></div></div>
      <div class="toolbar">
        <el-input v-model="groups.query.keyword" clearable :prefix-icon="Search" placeholder="Tìm tên nhóm giảng viên"
          @keyup.enter="groups.search(classId)" @clear="groups.search(classId)" />
        <el-button @click="groups.search(classId)">Tìm kiếm</el-button>
      </div>
      <el-alert v-if="groups.loadError" type="error" show-icon :closable="false" :title="groups.loadError" class="mb">
        <el-button v-if="!groups.unavailable" size="small" @click="groups.load(classId)">Thử lại</el-button>
        <RouterLink v-else :to="{ name: 'student-classes' }">Về danh sách lớp</RouterLink>
      </el-alert>
      <el-table v-loading="groups.loading" :data="groups.rows" row-key="id" stripe @row-click="(row) => openGroup(row.id)">
        <template #empty><EmptyState v-if="!groups.loadError" :title="groups.query.keyword ? 'Không tìm thấy nhóm phù hợp' : 'Lớp chưa có nhóm giảng viên đang hoạt động'" /></template>
        <el-table-column prop="name" label="Nhóm giảng viên" min-width="210" />
        <el-table-column label="Giảng viên phụ trách" min-width="260">
          <template #default="{ row }">
            <div v-if="row.lecturers.length" class="lecturer-list">
              <span v-for="lecturer in row.lecturers" :key="lecturer.lecturerId">
                {{ lecturer.fullName }}
                <el-tag size="small" :type="lecturer.role === 'LEADER' ? 'primary' : 'info'" effect="plain">
                  {{ lecturer.role === 'LEADER' ? 'Trưởng nhóm' : 'Hỗ trợ' }}
                </el-tag>
              </span>
            </div>
            <span v-else class="text-muted">Chưa có giảng viên hiệu lực</span>
          </template>
        </el-table-column>
        <el-table-column label="Mô tả" min-width="220"><template #default="{ row }">{{ row.description ?? 'Chưa cập nhật' }}</template></el-table-column>
        <el-table-column prop="publishedTopicCount" label="Chủ đề đã công bố" width="170" />
      </el-table>
      <el-pagination v-if="groups.total > 0" v-model:current-page="groups.query.page" v-model:page-size="groups.query.pageSize"
        class="pager" background layout="total, sizes, prev, pager, next" :page-sizes="[10, 20, 50]" :total="groups.total"
        @current-change="groups.load(classId)" @size-change="groups.search(classId)" />
    </section>
  </div>
</template>

<style scoped>
.title-row { display: flex; justify-content: space-between; align-items: flex-start; gap: 16px; margin-bottom: 18px; }
.header-actions { display: flex; align-items: center; flex-wrap: wrap; gap: 16px; }
.quick-links { margin-bottom: 12px; }
.title-row h2, .title-row p { margin: 0 0 6px; }
.desc :deep(.el-descriptions__label) { width: 180px; }
.groups-card { margin-top: 20px; }
.section-head h2, .section-head p { margin: 0 0 6px; }
.toolbar { display: flex; gap: 10px; max-width: 520px; margin: 16px 0; }
.mb { margin-bottom: 16px; }
.pager { margin-top: 16px; justify-content: flex-end; flex-wrap: wrap; }
.groups-card :deep(.el-table__row) { cursor: pointer; }
.lecturer-list { display: flex; flex-direction: column; align-items: flex-start; gap: 5px; }
.lecturer-list > span { display: flex; align-items: center; gap: 7px; }
@media (max-width: 767px) { .desc :deep(.el-descriptions__label) { width: 120px; } }
</style>
