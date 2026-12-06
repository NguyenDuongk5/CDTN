<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { Search } from '@element-plus/icons-vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import type { StudentClassDto, StudentTopicDto, TopicDifficulty } from '@/api/types'
import { studentApi } from '@/api/student'
import { toApiError } from '@/api/errors'
import { DIFFICULTY_LABELS } from '@/utils/labels'
import { toProposalPayload, type StudentProposalForm } from '@/utils/studentRequests'
import EmptyState from '@/components/EmptyState.vue'
import { useStudentTopics } from '@/composables/useStudentTopics'

const props = defineProps<{ classId: string; groupId: string }>()
const router = useRouter()
const classKey = computed(() => Number(props.classId))
const groupKey = computed(() => Number(props.groupId))
const topics = reactive(useStudentTopics())
const studentClass = ref<StudentClassDto | null>(null)
const proposalOpen = ref(false)
const submitting = ref(false)
const proposalFormRef = ref<FormInstance>()
const proposalErrors = ref<Record<string, string>>({})
const proposalForm = reactive<StudentProposalForm>({
  title: '', description: '', objective: '', technologies: '', field: '', difficulty: '', studentNote: '',
})
const proposalRules: FormRules<StudentProposalForm> = {
  title: [{ required: true, whitespace: true, message: 'Vui lòng nhập tên chủ đề.', trigger: 'blur' }, { max: 300, message: 'Tên không được vượt quá 300 ký tự.', trigger: 'blur' }],
  description: [{ required: true, whitespace: true, message: 'Vui lòng nhập mô tả.', trigger: 'blur' }, { max: 8000, message: 'Mô tả không được vượt quá 8000 ký tự.', trigger: 'blur' }],
  objective: [{ required: true, whitespace: true, message: 'Vui lòng nhập mục tiêu.', trigger: 'blur' }, { max: 8000, message: 'Mục tiêu không được vượt quá 8000 ký tự.', trigger: 'blur' }],
  technologies: [{ max: 500, message: 'Công nghệ không được vượt quá 500 ký tự.', trigger: 'blur' }],
  field: [{ max: 150, message: 'Lĩnh vực không được vượt quá 150 ký tự.', trigger: 'blur' }],
  studentNote: [{ max: 1000, message: 'Ghi chú không được vượt quá 1000 ký tự.', trigger: 'blur' }],
}

async function reloadClassStatus() {
  const requestedClassId = classKey.value
  try {
    const value = await studentApi.getClass(requestedClassId)
    if (classKey.value === requestedClassId) studentClass.value = value
  } catch {
    // Giữ lỗi mutation làm thông báo chính; quyền cuối cùng vẫn do backend quyết định.
  }
}

watch([classKey, groupKey], () => {
  topics.clear()
  studentClass.value = null
  topics.query.page = 1
  topics.query.keyword = ''
  topics.query.difficulty = ''
  void topics.load(classKey.value, groupKey.value)
  const requestedClassId = classKey.value
  void studentApi.getClass(requestedClassId).then((value) => {
    if (classKey.value === requestedClassId) studentClass.value = value
  }).catch(() => {
    if (classKey.value === requestedClassId) studentClass.value = null
  })
}, { immediate: true })

function search() {
  void topics.search(classKey.value, groupKey.value)
}

function open(topic: StudentTopicDto) {
  void router.push({ name: 'student-topic-detail', params: { classId: classKey.value, groupId: groupKey.value, topicId: topic.id } })
}

function openProposal() {
  if (studentClass.value?.status !== 'OPEN') {
    ElMessage.warning('Lớp hiện không mở nhận đề xuất mới.')
    return
  }
  proposalErrors.value = {}
  proposalOpen.value = true
}

async function submitProposal() {
  if (!await proposalFormRef.value?.validate().catch(() => false)) return
  submitting.value = true
  proposalErrors.value = {}
  try {
    await studentApi.submitProposal(classKey.value, groupKey.value, toProposalPayload(proposalForm))
    proposalOpen.value = false
    Object.assign(proposalForm, { title: '', description: '', objective: '', technologies: '', field: '', difficulty: '', studentNote: '' })
    ElMessage.success('Đã gửi, chờ giảng viên duyệt.')
  } catch (reason) {
    const error = toApiError(reason)
    if (error.status === 404) {
      proposalOpen.value = false
      topics.clear()
      topics.unavailable = true
      topics.loadError = 'Nhóm giảng viên không còn khả dụng hoặc quyền truy cập của bạn đã thay đổi.'
      return
    }
    proposalErrors.value = Object.fromEntries(Object.entries(error.fieldErrors).map(([key, messages]) => [key, messages.join(' ')]))
    if (error.status === 409) await reloadClassStatus()
    ElMessage.error(error.message)
  } finally {
    submitting.value = false
  }
}
</script>

<template>
  <div>
    <div class="page-header">
      <div><h1>Chủ đề của nhóm giảng viên</h1><p>Chỉ hiển thị các chủ đề đã được công bố.</p></div>
      <div class="header-actions">
        <el-button type="primary" :disabled="studentClass?.status !== 'OPEN'" @click="openProposal">Đề xuất chủ đề mới</el-button>
        <RouterLink :to="{ name: 'student-class-detail', params: { id: classKey } }">← Quay lại lớp</RouterLink>
      </div>
    </div>
    <el-alert v-if="studentClass?.status === 'LOCKED'" type="warning" show-icon :closable="false" class="mb"
      title="Lớp đã khóa: bạn vẫn có thể xem chủ đề nhưng không thể gửi đề xuất mới." />
    <section class="app-card">
      <div class="toolbar">
        <el-input v-model="topics.query.keyword" clearable :prefix-icon="Search" class="toolbar__search"
          placeholder="Tìm mã, tên, công nghệ hoặc lĩnh vực" @keyup.enter="search" @clear="search" />
        <el-select v-model="topics.query.difficulty" clearable placeholder="Tất cả độ khó" class="toolbar__filter" @change="search">
          <el-option v-for="(label, key) in DIFFICULTY_LABELS" :key="key" :label="label" :value="key" />
        </el-select>
        <el-button @click="search">Tìm kiếm</el-button>
      </div>
      <el-alert v-if="topics.loadError" type="error" show-icon :closable="false" :title="topics.loadError" class="mb">
        <el-button v-if="!topics.unavailable" size="small" @click="topics.load(classKey, groupKey)">Thử lại</el-button>
        <template v-else>
          <RouterLink :to="{ name: 'student-class-detail', params: { id: classKey } }">Quay lại lớp</RouterLink>
          <span class="sep">·</span><RouterLink :to="{ name: 'student-classes' }">Danh sách lớp</RouterLink>
        </template>
      </el-alert>
      <el-table v-loading="topics.loading" :data="topics.rows" row-key="id" stripe @row-click="open">
        <template #empty><EmptyState v-if="!topics.loadError" :title="topics.query.keyword || topics.query.difficulty ? 'Không có chủ đề phù hợp' : 'Nhóm chưa có chủ đề đã công bố'" /></template>
        <el-table-column label="Chủ đề" min-width="260"><template #default="{ row }"><strong>{{ row.code ?? 'Chưa cập nhật' }}</strong><div>{{ row.title }}</div></template></el-table-column>
        <el-table-column label="Giảng viên hướng dẫn" min-width="190"><template #default="{ row }">{{ row.supervisorLecturerName ?? 'Chưa cập nhật' }}</template></el-table-column>
        <el-table-column label="Tối đa" width="100"><template #default="{ row }">{{ row.maxMember ?? 'Chưa cập nhật' }}</template></el-table-column>
        <el-table-column label="Độ khó" width="120"><template #default="{ row }">{{ DIFFICULTY_LABELS[row.difficulty as TopicDifficulty] }}</template></el-table-column>
        <el-table-column label="Cấu hình đăng ký" width="160">
          <template #default="{ row }">
            <el-tag v-if="row.registrationStatus === 'LOCKED'" type="warning">Đăng ký đã khóa</el-tag>
            <el-tag v-else-if="row.registrationStatus === 'OPEN'" type="info" effect="plain">Cấu hình mở</el-tag>
            <span v-else class="text-muted">Chưa cập nhật</span>
          </template>
        </el-table-column>
      </el-table>
      <el-pagination v-if="topics.total > 0" v-model:current-page="topics.query.page" v-model:page-size="topics.query.pageSize"
        class="pager" background layout="total, sizes, prev, pager, next" :page-sizes="[10, 20, 50]" :total="topics.total"
        @current-change="topics.load(classKey, groupKey)" @size-change="search" />
    </section>

    <el-dialog v-model="proposalOpen" title="Đề xuất chủ đề mới" width="min(720px, 94vw)" :close-on-click-modal="false" :close-on-press-escape="!submitting" :show-close="!submitting">
      <el-alert type="info" :closable="false" show-icon title="Đề xuất chỉ được tạo thành chủ đề chính thức sau khi giảng viên duyệt." class="mb" />
      <el-form ref="proposalFormRef" :model="proposalForm" :rules="proposalRules" label-position="top" :disabled="submitting" @submit.prevent="submitProposal">
        <el-form-item label="Tên chủ đề" prop="title" :error="proposalErrors.title">
          <el-input v-model="proposalForm.title" maxlength="300" show-word-limit />
        </el-form-item>
        <el-form-item label="Mô tả" prop="description" :error="proposalErrors.description">
          <el-input v-model="proposalForm.description" type="textarea" :rows="4" maxlength="8000" show-word-limit />
        </el-form-item>
        <el-form-item label="Mục tiêu" prop="objective" :error="proposalErrors.objective">
          <el-input v-model="proposalForm.objective" type="textarea" :rows="4" maxlength="8000" show-word-limit />
        </el-form-item>
        <div class="form-grid">
          <el-form-item label="Công nghệ (tùy chọn)" prop="technologies" :error="proposalErrors.technologies">
            <el-input v-model="proposalForm.technologies" maxlength="500" show-word-limit />
          </el-form-item>
          <el-form-item label="Lĩnh vực (tùy chọn)" prop="field" :error="proposalErrors.field">
            <el-input v-model="proposalForm.field" maxlength="150" show-word-limit />
          </el-form-item>
          <el-form-item label="Độ khó (tùy chọn)" prop="difficulty" :error="proposalErrors.difficulty">
            <el-select v-model="proposalForm.difficulty" clearable placeholder="Chưa xác định" style="width: 100%">
              <el-option v-for="(label, key) in DIFFICULTY_LABELS" :key="key" :label="label" :value="key" />
            </el-select>
          </el-form-item>
        </div>
        <el-form-item label="Ghi chú cho giảng viên (tùy chọn)" prop="studentNote" :error="proposalErrors.studentNote">
          <el-input v-model="proposalForm.studentNote" type="textarea" :rows="3" maxlength="1000" show-word-limit />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button :disabled="submitting" @click="proposalOpen = false">Hủy</el-button>
        <el-button type="primary" :loading="submitting" @click="submitProposal">Gửi đề xuất</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.toolbar { display: flex; flex-wrap: wrap; gap: 10px; margin-bottom: 16px; }
.header-actions { display: flex; align-items: center; flex-wrap: wrap; gap: 12px; }
.form-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 0 16px; }
.toolbar__search { flex: 1 1 280px; max-width: 420px; }
.toolbar__filter { width: 180px; }
.mb { margin-bottom: 16px; }
.sep { margin: 0 8px; }
.pager { margin-top: 16px; justify-content: flex-end; flex-wrap: wrap; }
:deep(.el-table__row) { cursor: pointer; }
@media (max-width: 600px) { .toolbar__filter { width: 100%; } .form-grid { grid-template-columns: 1fr; } }
</style>
