<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { studentApi } from '@/api/student'
import { toApiError } from '@/api/errors'
import type { ProgressStatus, StudentClassDto, StudentTopicDto, TopicDifficulty } from '@/api/types'
import { DIFFICULTY_LABELS, PROGRESS_LABELS, PROGRESS_TAG, formatDateTime } from '@/utils/labels'
import { legacyTopicValue, studentTopicRegistrationLabel, studentTopicTimeLabel } from '@/utils/studentTopics'

const props = defineProps<{ classId: string; groupId: string; topicId: string }>()
const classKey = computed(() => Number(props.classId))
const groupKey = computed(() => Number(props.groupId))
const topicKey = computed(() => Number(props.topicId))
const topic = ref<StudentTopicDto | null>(null)
const studentClass = ref<StudentClassDto | null>(null)
const loading = ref(false)
const loadError = ref<string | null>(null)
const unavailable = ref(false)
const registerOpen = ref(false)
const submitting = ref(false)
const registerFormRef = ref<FormInstance>()
const registerForm = ref({ studentNote: '' })
const registerErrors = ref<Record<string, string>>({})
const registerRules: FormRules = {
  studentNote: [{ max: 1000, message: 'Ghi chú không được vượt quá 1000 ký tự.', trigger: 'blur' }],
}
let sequence = 0

async function load() {
  const request = ++sequence
  topic.value = null
  studentClass.value = null
  loading.value = true
  loadError.value = null
  unavailable.value = false
  try {
    const [result, classResult] = await Promise.all([
      studentApi.getTopic(classKey.value, groupKey.value, topicKey.value),
      studentApi.getClass(classKey.value),
    ])
    if (request === sequence) {
      topic.value = result
      studentClass.value = classResult
    }
  } catch (reason) {
    if (request !== sequence) return
    const error = toApiError(reason)
    unavailable.value = error.status === 404
    loadError.value = error.status === 404
      ? 'Chủ đề không còn khả dụng, đã bị ẩn hoặc quyền truy cập của bạn đã thay đổi.' : error.message
  } finally {
    if (request === sequence) loading.value = false
  }
}

watch([classKey, groupKey, topicKey], () => void load(), { immediate: true })

function openRegistration() {
  if (studentClass.value?.status !== 'OPEN') {
    ElMessage.warning('Lớp hiện không mở nhận đăng ký chủ đề.')
    return
  }
  registerErrors.value = {}
  registerOpen.value = true
}

async function submitRegistration() {
  if (!await registerFormRef.value?.validate().catch(() => false)) return
  submitting.value = true
  registerErrors.value = {}
  try {
    await studentApi.submitRegistration(classKey.value, groupKey.value, topicKey.value, {
      studentNote: registerForm.value.studentNote.trim() || null,
    })
    registerOpen.value = false
    registerForm.value.studentNote = ''
    ElMessage.success('Đã gửi, chờ giảng viên duyệt.')
  } catch (reason) {
    const error = toApiError(reason)
    if (error.status === 404) {
      registerOpen.value = false
      topic.value = null
      unavailable.value = true
      loadError.value = 'Chủ đề không còn khả dụng hoặc quyền truy cập của bạn đã thay đổi.'
      return
    }
    registerErrors.value = Object.fromEntries(Object.entries(error.fieldErrors).map(([key, messages]) => [key, messages.join(' ')]))
    if (error.status === 409) {
      try {
        const value = await studentApi.getClass(classKey.value)
        if (classKey.value === value.id) studentClass.value = value
      } catch {
        // Giữ lỗi mutation làm thông báo chính; quyền cuối cùng vẫn do backend quyết định.
      }
    }
    ElMessage.error(error.message)
  } finally {
    submitting.value = false
  }
}
</script>

<template>
  <div>
    <div class="page-header">
      <div><h1>Chi tiết chủ đề</h1><p v-if="topic">{{ topic.lecturerGroupName }}</p></div>
      <RouterLink :to="{ name: 'student-group-topics', params: { classId: classKey, groupId: groupKey } }">← Danh sách chủ đề</RouterLink>
    </div>
    <section class="app-card" v-loading="loading">
      <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError">
        <el-button v-if="!unavailable" size="small" @click="load">Thử lại</el-button>
        <template v-else>
          <RouterLink :to="{ name: 'student-group-topics', params: { classId: classKey, groupId: groupKey } }">Quay lại nhóm</RouterLink>
          <span class="sep">·</span><RouterLink :to="{ name: 'student-classes' }">Danh sách lớp</RouterLink>
        </template>
      </el-alert>
      <template v-else-if="topic">
        <el-alert v-if="studentClass?.status === 'LOCKED'" type="warning" show-icon :closable="false" class="note"
          title="Lớp đã khóa: bạn vẫn có thể xem chủ đề nhưng không thể gửi đăng ký mới." />
        <div class="title-row">
          <div><h2>{{ topic.code ?? 'Chưa cập nhật' }} · {{ topic.title }}</h2><p class="text-muted">{{ topic.lecturerGroupName }}</p></div>
          <div class="tags">
            <el-tag v-if="topic.registrationStatus === 'LOCKED'" type="warning">{{ studentTopicRegistrationLabel(topic.registrationStatus) }}</el-tag>
            <el-tag v-else-if="topic.registrationStatus === 'OPEN'" type="info" effect="plain">{{ studentTopicRegistrationLabel(topic.registrationStatus) }}</el-tag>
            <el-tag v-if="topic.requiresCompletion" type="danger" effect="plain">Cần hoàn thiện thông tin</el-tag>
          </div>
        </div>
        <el-descriptions :column="2" border class="desc">
          <el-descriptions-item label="Giảng viên hướng dẫn">{{ topic.supervisorLecturerName ?? 'Chưa cập nhật' }}</el-descriptions-item>
          <el-descriptions-item label="Số thành viên tối đa">{{ topic.maxMember ?? 'Chưa cập nhật' }}</el-descriptions-item>
          <el-descriptions-item label="Độ khó">{{ DIFFICULTY_LABELS[topic.difficulty as TopicDifficulty] }}</el-descriptions-item>
          <el-descriptions-item label="Lĩnh vực">{{ legacyTopicValue(topic.field) }}</el-descriptions-item>
          <el-descriptions-item label="Bắt đầu đăng ký">{{ studentTopicTimeLabel(topic.registrationStart) }}</el-descriptions-item>
          <el-descriptions-item label="Kết thúc đăng ký">{{ studentTopicTimeLabel(topic.registrationEnd) }}</el-descriptions-item>
          <el-descriptions-item label="Mô tả" :span="2"><span class="pre">{{ topic.description }}</span></el-descriptions-item>
          <el-descriptions-item label="Mục tiêu" :span="2"><span class="pre">{{ legacyTopicValue(topic.objective) }}</span></el-descriptions-item>
          <el-descriptions-item label="Yêu cầu" :span="2"><span class="pre">{{ legacyTopicValue(topic.requirements) }}</span></el-descriptions-item>
          <el-descriptions-item label="Sản phẩm dự kiến" :span="2"><span class="pre">{{ legacyTopicValue(topic.expectedOutput) }}</span></el-descriptions-item>
          <el-descriptions-item label="Công nghệ" :span="2">{{ legacyTopicValue(topic.technologies) }}</el-descriptions-item>
        </el-descriptions>
        <section class="assignment-card">
          <h3>Nhóm sinh viên thực hiện</h3>
          <el-empty v-if="!topic.currentAssignment" :image-size="72" description="Chủ đề chưa được giao cho nhóm sinh viên" />
          <template v-else>
            <div class="assignment-head">
              <div>
                <strong>{{ topic.currentAssignment.studentGroupName }}</strong>
                <p class="text-muted">Giao lúc {{ formatDateTime(topic.currentAssignment.assignedAt) }}</p>
              </div>
              <el-tag :type="PROGRESS_TAG[topic.currentAssignment.progressStatus as ProgressStatus]">
                {{ PROGRESS_LABELS[topic.currentAssignment.progressStatus as ProgressStatus] }}
              </el-tag>
            </div>
            <el-alert v-if="topic.currentAssignment.progressStatus === 'NOT_STARTED'" type="info" show-icon :closable="false"
              title="Nhóm đang giữ chỗ và chưa bắt đầu thực hiện." class="assignment-note" />
            <el-table :data="topic.currentAssignment.members" row-key="studentId" size="small">
              <el-table-column label="Sinh viên" min-width="220">
                <template #default="{ row }"><strong>{{ row.fullName }}</strong><div class="text-muted">{{ row.studentCode }}</div></template>
              </el-table-column>
              <el-table-column label="Vai trò" width="130">
                <template #default="{ row }"><el-tag v-if="row.isLeader" size="small">Trưởng nhóm</el-tag><span v-else>Thành viên</span></template>
              </el-table-column>
            </el-table>
          </template>
        </section>
        <el-alert v-if="topic.registrationStatus === 'OPEN'" type="info" show-icon :closable="false" class="note"
          title="Chủ đề đang được cấu hình mở đăng ký. Khả năng đăng ký thực tế chưa được xác nhận ở bước này." />
        <div class="actions">
          <el-button type="primary" :disabled="studentClass?.status !== 'OPEN' || topic.registrationStatus !== 'OPEN' || topic.requiresCompletion" @click="openRegistration">
            Đăng ký chủ đề
          </el-button>
          <span v-if="studentClass?.status === 'LOCKED'" class="text-muted">Lớp đang khóa đăng ký và đề xuất mới.</span>
          <span v-else-if="topic.registrationStatus === 'LOCKED'" class="text-muted">Đăng ký của chủ đề đang bị khóa.</span>
          <span v-else-if="topic.requiresCompletion" class="text-muted">Chủ đề cần được giảng viên hoàn thiện trước khi đăng ký.</span>
        </div>
      </template>
    </section>

    <el-dialog v-model="registerOpen" title="Đăng ký chủ đề" width="min(520px, 94vw)" :close-on-click-modal="false" :close-on-press-escape="!submitting" :show-close="!submitting">
      <p>Yêu cầu sẽ được gửi tới giảng viên để xét duyệt. Máy chủ sẽ kiểm tra lại lịch, trạng thái, nhóm và việc chủ đề đã được giữ chỗ hay chưa.</p>
      <el-form ref="registerFormRef" :model="registerForm" :rules="registerRules" label-position="top" :disabled="submitting" @submit.prevent="submitRegistration">
        <el-form-item label="Ghi chú (tùy chọn)" prop="studentNote" :error="registerErrors.studentNote">
          <el-input v-model="registerForm.studentNote" type="textarea" :rows="4" maxlength="1000" show-word-limit placeholder="Thông tin muốn gửi tới giảng viên" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button :disabled="submitting" @click="registerOpen = false">Hủy</el-button>
        <el-button type="primary" :loading="submitting" @click="submitRegistration">Gửi đăng ký</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.title-row { display: flex; justify-content: space-between; align-items: flex-start; gap: 16px; margin-bottom: 18px; }
.title-row h2, .title-row p { margin: 0 0 6px; }
.tags { display: flex; flex-wrap: wrap; gap: 8px; justify-content: flex-end; }
.desc :deep(.el-descriptions__label) { width: 180px; }
.pre { white-space: pre-wrap; }
.note { margin-top: 16px; }
.actions { display: flex; align-items: center; flex-wrap: wrap; gap: 12px; margin-top: 16px; }
.assignment-card { margin-top: 20px; padding: 16px; border: 1px solid var(--app-border); border-radius: 10px; }
.assignment-card h3 { margin: 0 0 14px; }
.assignment-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 12px; margin-bottom: 12px; }
.assignment-head p { margin: 4px 0 0; }
.assignment-note { margin-bottom: 12px; }
.sep { margin: 0 8px; }
@media (max-width: 767px) { .title-row { flex-direction: column; } .tags { justify-content: flex-start; } .desc :deep(.el-descriptions__label) { width: 120px; } }
</style>
