<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { Search } from '@element-plus/icons-vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import type { StudentClassDto, StudentTopicDto, TopicDifficulty, TopicSuggestion } from '@/api/types'
import { studentApi } from '@/api/student'
import { aiApi } from '@/api/ai'
import { toApiError } from '@/api/errors'
import { DIFFICULTY_LABELS } from '@/utils/labels'
import { toProposalPayload, type StudentProposalForm } from '@/utils/studentRequests'
import EmptyState from '@/components/EmptyState.vue'
import { useStudentTopics } from '@/composables/useStudentTopics'
import { hasSuggestionCriteria, suggestionToProposal, toSuggestionRequest, type SuggestionCriteriaValues } from '@/utils/topicSuggestions'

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
const aiOpen = ref(false)
const aiLoading = ref(false)
const aiError = ref<string | null>(null)
const aiFieldErrors = ref<Record<string, string>>({})
const aiSuggestions = ref<TopicSuggestion[]>([])
const expandedSuggestion = ref<number | undefined>(undefined)
const aiFormRef = ref<FormInstance>()
const aiCriteria = reactive<SuggestionCriteriaValues>({
  field: '', technologies: '', difficulty: '', initialIdea: '', problemStatement: '', additionalRequirements: '',
})
let aiSequence = 0
const proposalRules: FormRules<StudentProposalForm> = {
  title: [{ required: true, whitespace: true, message: 'Vui lòng nhập tên chủ đề.', trigger: 'blur' }, { max: 300, message: 'Tên không được vượt quá 300 ký tự.', trigger: 'blur' }],
  description: [{ required: true, whitespace: true, message: 'Vui lòng nhập mô tả.', trigger: 'blur' }, { max: 8000, message: 'Mô tả không được vượt quá 8000 ký tự.', trigger: 'blur' }],
  objective: [{ required: true, whitespace: true, message: 'Vui lòng nhập mục tiêu.', trigger: 'blur' }, { max: 8000, message: 'Mục tiêu không được vượt quá 8000 ký tự.', trigger: 'blur' }],
  technologies: [{ max: 500, message: 'Công nghệ không được vượt quá 500 ký tự.', trigger: 'blur' }],
  field: [{ max: 150, message: 'Lĩnh vực không được vượt quá 150 ký tự.', trigger: 'blur' }],
  studentNote: [{ max: 1000, message: 'Ghi chú không được vượt quá 1000 ký tự.', trigger: 'blur' }],
}
const aiRules: FormRules<SuggestionCriteriaValues> = {
  field: [{ max: 150, message: 'Lĩnh vực không được vượt quá 150 ký tự.', trigger: 'blur' }],
  technologies: [{ max: 500, message: 'Công nghệ không được vượt quá 500 ký tự.', trigger: 'blur' }],
  initialIdea: [{ max: 4000, message: 'Ý tưởng ban đầu không được vượt quá 4000 ký tự.', trigger: 'blur' }],
  problemStatement: [{ max: 4000, message: 'Vấn đề không được vượt quá 4000 ký tự.', trigger: 'blur' }],
  additionalRequirements: [{ max: 2000, message: 'Yêu cầu bổ sung không được vượt quá 2000 ký tự.', trigger: 'blur' }],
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
  aiSequence++
  aiOpen.value = false
  aiLoading.value = false
  aiError.value = null
  aiFieldErrors.value = {}
  aiSuggestions.value = []
  expandedSuggestion.value = undefined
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

function resetAiCriteria() {
  Object.assign(aiCriteria, { field: '', technologies: '', difficulty: '', initialIdea: '', problemStatement: '', additionalRequirements: '' })
  aiError.value = null
  aiSuggestions.value = []
  expandedSuggestion.value = undefined
}

function openAi() {
  if (studentClass.value?.status !== 'OPEN' || !studentClass.value.allowProposal) {
    ElMessage.warning('Lớp hiện không nhận đề xuất chủ đề mới.')
    return
  }
  resetAiCriteria()
  aiOpen.value = true
}

async function generateSuggestions() {
  if (aiLoading.value) return
  if (!await aiFormRef.value?.validate().catch(() => false)) return
  if (!hasSuggestionCriteria(aiCriteria)) {
    aiError.value = 'Hãy nhập ít nhất một tiêu chí để tạo gợi ý.'
    return
  }
  const request = ++aiSequence
  aiLoading.value = true
  aiError.value = null
  aiFieldErrors.value = {}
  aiSuggestions.value = []
  expandedSuggestion.value = undefined
  try {
    const result = await aiApi.suggestTopics(classKey.value, groupKey.value, toSuggestionRequest(aiCriteria))
    if (request !== aiSequence || !aiOpen.value) return
    aiSuggestions.value = result.suggestions.slice(0, 5)
    if (aiSuggestions.value.length === 0) aiError.value = 'AI chưa trả về gợi ý phù hợp. Bạn có thể thử lại với tiêu chí khác.'
  } catch (reason) {
    if (request !== aiSequence) return
    const error = toApiError(reason)
    if (error.status === 404) {
      aiOpen.value = false
      topics.clear()
      topics.unavailable = true
      topics.loadError = 'Lớp hoặc nhóm giảng viên không còn khả dụng.'
      return
    }
    aiFieldErrors.value = Object.fromEntries(Object.entries(error.fieldErrors)
      .filter(([key]) => key !== 'request')
      .map(([key, values]) => [key, values.join(' ')]))
    const messages = Object.values(error.fieldErrors).flat()
    if (error.status === 429) aiError.value = 'Bạn đã dùng hết lượt gợi ý trong thời gian hiện tại. Vui lòng thử lại sau.'
    else if (error.status === 502) aiError.value = 'AI trả về dữ liệu không hợp lệ. Bạn có thể tạo lại gợi ý.'
    else if (error.status === 503) aiError.value = 'Dịch vụ AI hiện chưa sẵn sàng. Bạn vẫn có thể nhập đề xuất thủ công.'
    else if (error.status === 504) aiError.value = 'AI phản hồi quá lâu. Vui lòng thử lại sau.'
    else aiError.value = messages.length ? messages.join(' ') : error.message
  } finally {
    if (request === aiSequence) aiLoading.value = false
  }
}

function useSuggestion(suggestion: TopicSuggestion) {
  Object.assign(proposalForm, suggestionToProposal(suggestion, aiCriteria.field))
  proposalErrors.value = {}
  aiOpen.value = false
  proposalOpen.value = true
  ElMessage.info('Đã chuyển gợi ý vào form. Hãy xem và chỉnh sửa trước khi gửi đề xuất.')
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
  <div class="topics-page">
    <!-- HEADER -->
    <header class="page-header">
      <div class="header-main">
        <div class="breadcrumb">
          <RouterLink :to="{ name: 'student-classes' }">Lớp của tôi</RouterLink>
          <span>/</span>
          <RouterLink :to="{ name: 'student-class-detail', params: { id: classKey } }">
            Chi tiết lớp
          </RouterLink>
          <span>/</span>
          <span>Chủ đề</span>
        </div>

        <div class="heading-content">
          <div class="heading-icon">
            <el-icon><Search /></el-icon>
          </div>
          <div>
            <h1>Chủ đề của nhóm giảng viên</h1>
            <p>Khám phá, tìm kiếm và lựa chọn đề tài phù hợp cho nhóm của bạn.</p>
          </div>
        </div>
      </div>

      <div class="header-actions">
        <el-button
          type="primary"
          :disabled="studentClass?.status !== 'OPEN' || !studentClass?.allowProposal"
          @click="openProposal"
        >
          Đề xuất chủ đề mới
        </el-button>

        <el-button
          :disabled="studentClass?.status !== 'OPEN' || !studentClass?.allowProposal"
          @click="openAi"
        >
          <el-icon><Search /></el-icon>
          AI gợi ý chủ đề
        </el-button>
      </div>
    </header>

    <!-- CLASS STATUS -->
    <el-alert
      v-if="studentClass?.status === 'LOCKED'"
      type="warning"
      show-icon
      :closable="false"
      class="status-alert"
      title="Lớp đã khóa: bạn vẫn có thể xem chủ đề nhưng không thể gửi đề xuất mới."
    />

    <el-alert
      v-if="studentClass?.status === 'CLOSED'"
      type="info"
      show-icon
      :closable="false"
      class="status-alert"
      title="Lớp đã đóng: bạn chỉ có thể xem thông tin các chủ đề."
    />

    <!-- TOPIC LIST -->
    <section class="app-card topic-section">
      <div class="section-heading">
        <div>
          <div class="section-label">DANH SÁCH CHUYÊN MÔN</div>
          <h2>Các chủ đề đã công bố</h2>
          <p>Chỉ những chủ đề được giảng viên công bố mới xuất hiện tại đây.</p>
        </div>

        <div class="topic-count">
          <strong>{{ topics.total }}</strong>
          <span>Chủ đề</span>
        </div>
      </div>

      <!-- SEARCH -->
      <div class="search-toolbar">
        <el-input
          v-model="topics.query.keyword"
          clearable
          :prefix-icon="Search"
          placeholder="Tìm theo mã, tên, công nghệ hoặc lĩnh vực..."
          @keyup.enter="search"
          @clear="search"
        />

        <el-select
          v-model="topics.query.difficulty"
          clearable
          placeholder="Tất cả độ khó"
          @change="search"
        >
          <el-option
            v-for="(label, key) in DIFFICULTY_LABELS"
            :key="key"
            :label="label"
            :value="key"
          />
        </el-select>

        <el-button type="primary" @click="search">Tìm kiếm</el-button>
      </div>

      <!-- ERROR -->
      <el-alert
        v-if="topics.loadError"
        type="error"
        show-icon
        :closable="false"
        :title="topics.loadError"
        class="status-alert"
      >
        <el-button
          v-if="!topics.unavailable"
          size="small"
          @click="topics.load(classKey, groupKey)"
        >
          Thử lại
        </el-button>

        <template v-else>
          <RouterLink :to="{ name: 'student-class-detail', params: { id: classKey } }">
            Quay lại lớp
          </RouterLink>
          <span class="sep">·</span>
          <RouterLink :to="{ name: 'student-classes' }">
            Danh sách lớp
          </RouterLink>
        </template>
      </el-alert>

      <!-- TOPIC CARDS -->
      <div v-loading="topics.loading" class="topic-grid">
        <template v-if="topics.rows.length">
          <article
            v-for="topic in topics.rows"
            :key="topic.id"
            class="topic-card"
            @click="open(topic)"
          >
            <div class="topic-card-top">
              <span class="topic-code">{{ topic.code ?? 'CHƯA CẬP NHẬT MÃ' }}</span>
              <el-tag
                :type="topic.registrationStatus === 'OPEN' ? 'success' : 'warning'"
                effect="light"
                size="small"
              >
                {{ topic.registrationStatus === 'OPEN' ? 'Đang mở đăng ký' : 'Đã khóa đăng ký' }}
              </el-tag>
            </div>

            <h3>{{ topic.title }}</h3>

            <div class="topic-supervisor">
              <div class="supervisor-avatar">
                {{ (topic.supervisorLecturerName ?? 'G').charAt(0).toUpperCase() }}
              </div>
              <div>
                <span>GIẢNG VIÊN HƯỚNG DẪN</span>
                <strong>{{ topic.supervisorLecturerName ?? 'Chưa cập nhật' }}</strong>
              </div>
            </div>

            <div class="topic-meta">
              <div class="meta-item">
                <span>ĐỘ KHÓ</span>
                <strong>
                  {{ DIFFICULTY_LABELS[topic.difficulty as TopicDifficulty] ?? 'Chưa cập nhật' }}
                </strong>
              </div>

              <div class="meta-item">
                <span>SỐ THÀNH VIÊN TỐI ĐA</span>
                <strong>{{ topic.maxMember ?? 'Chưa cập nhật' }}</strong>
              </div>
            </div>

            <div class="topic-card-footer">
              <span>Xem chi tiết đề tài</span>
              <el-icon><Search /></el-icon>
            </div>
          </article>
        </template>

        <div v-else-if="!topics.loading" class="empty-topics">
          <EmptyState
            :title="
              topics.query.keyword || topics.query.difficulty
                ? 'Không tìm thấy chủ đề phù hợp'
                : 'Nhóm chưa có chủ đề được công bố'
            "
            description="Các chủ đề sẽ xuất hiện sau khi giảng viên công bố."
          />
        </div>
      </div>

      <!-- PAGINATION -->
      <div v-if="topics.total > 0" class="pagination-wrap">
        <el-pagination
          v-model:current-page="topics.query.page"
          v-model:page-size="topics.query.pageSize"
          background
          layout="total, sizes, prev, pager, next"
          :page-sizes="[10, 20, 50]"
          :total="topics.total"
          @current-change="topics.load(classKey, groupKey)"
          @size-change="search"
        />
      </div>
    </section>

    <!-- AI DIALOG: giữ nguyên logic -->
    <el-dialog
      v-model="aiOpen"
      title="Trợ lý AI gợi ý chủ đề"
      width="min(860px, 96vw)"
      :close-on-click-modal="false"
      :close-on-press-escape="!aiLoading"
      :show-close="!aiLoading"
      class="custom-dialog"
    >
      <el-alert
        type="info"
        :closable="false"
        show-icon
        class="status-alert"
        title="Gợi ý do AI tạo chỉ mang tính tham khảo, chưa phải chủ đề chính thức và chưa được giảng viên phê duyệt."
      />

      <el-form
        ref="aiFormRef"
        :model="aiCriteria"
        :rules="aiRules"
        label-position="top"
        :disabled="aiLoading"
        @submit.prevent="generateSuggestions"
      >
        <div class="form-grid">
          <el-form-item label="Lĩnh vực quan tâm" prop="field" :error="aiFieldErrors.field">
            <el-input v-model="aiCriteria.field" maxlength="150" show-word-limit placeholder="Ví dụ: Giáo dục, thương mại điện tử" />
          </el-form-item>

          <el-form-item label="Công nghệ mong muốn" prop="technologies" :error="aiFieldErrors.technologies">
            <el-input v-model="aiCriteria.technologies" maxlength="500" show-word-limit placeholder="Ví dụ: Vue, ASP.NET Core" />
          </el-form-item>

          <el-form-item label="Độ khó" prop="difficulty" :error="aiFieldErrors.difficulty">
            <el-select v-model="aiCriteria.difficulty" clearable placeholder="Không bắt buộc" style="width: 100%">
              <el-option v-for="(label, key) in DIFFICULTY_LABELS" :key="key" :label="label" :value="key" />
            </el-select>
          </el-form-item>

          <el-form-item label="Ý tưởng ban đầu (tùy chọn)" prop="initialIdea" :error="aiFieldErrors.initialIdea">
            <el-input v-model="aiCriteria.initialIdea" type="textarea" :rows="3" maxlength="4000" show-word-limit />
          </el-form-item>

          <el-form-item label="Vấn đề muốn giải quyết" prop="problemStatement" :error="aiFieldErrors.problemStatement">
            <el-input v-model="aiCriteria.problemStatement" type="textarea" :rows="3" maxlength="4000" show-word-limit />
          </el-form-item>

          <el-form-item label="Yêu cầu bổ sung (tùy chọn)" prop="additionalRequirements" :error="aiFieldErrors.additionalRequirements">
            <el-input v-model="aiCriteria.additionalRequirements" type="textarea" :rows="3" maxlength="2000" show-word-limit />
          </el-form-item>
        </div>
      </el-form>

      <el-alert v-if="aiError" type="error" show-icon :closable="false" class="status-alert" :title="aiError" />

      <div v-if="aiSuggestions.length" class="suggestions-grid">
        <el-card
          v-for="(suggestion, index) in aiSuggestions"
          :key="`${suggestion.title}-${index}`"
          class="suggestion-card"
          shadow="never"
        >
          <div class="suggestion-card__head">
            <h3>{{ suggestion.title }}</h3>
            <el-tag type="warning">Gợi ý AI</el-tag>
          </div>

          <p class="suggestion-card__notice">GỢI Ý AI — CHƯA PHẢI CHỦ ĐỀ CHÍNH THỨC</p>
          <p class="suggestion-card__text">{{ suggestion.description }}</p>

          <div class="suggestion-meta">
            <el-tag>{{ DIFFICULTY_LABELS[suggestion.difficulty] }}</el-tag>
            <span>{{ suggestion.technologies.join(', ') }}</span>
          </div>

          <el-button text type="primary" @click="expandedSuggestion = expandedSuggestion === index ? undefined : index">
            {{ expandedSuggestion === index ? 'Thu gọn' : 'Xem chi tiết' }}
          </el-button>

          <div v-if="expandedSuggestion === index" class="suggestion-details">
            <p><strong>Mục tiêu:</strong> {{ suggestion.objective }}</p>
            <p><strong>Phạm vi:</strong> {{ suggestion.scope }}</p>
            <p><strong>Chức năng dự kiến:</strong></p>
            <ul><li v-for="item in suggestion.expectedFunctions" :key="item">{{ item }}</li></ul>
          </div>

          <el-button type="primary" plain @click="useSuggestion(suggestion)">
            Dùng gợi ý này
          </el-button>
        </el-card>
      </div>

      <template #footer>
        <el-button :disabled="aiLoading" @click="aiOpen = false">Đóng</el-button>
        <el-button type="primary" :loading="aiLoading" @click="generateSuggestions">
          {{ aiSuggestions.length ? 'Tạo lại gợi ý' : 'Gợi ý chủ đề bằng AI' }}
        </el-button>
      </template>
    </el-dialog>

    <!-- PROPOSAL DIALOG: giữ nguyên logic -->
    <el-dialog
      v-model="proposalOpen"
      title="Đề xuất chủ đề mới"
      width="min(720px, 94vw)"
      :close-on-click-modal="false"
      :close-on-press-escape="!submitting"
      :show-close="!submitting"
      class="custom-dialog"
    >
      <el-alert
        type="info"
        :closable="false"
        show-icon
        title="Đề xuất chỉ trở thành chủ đề chính thức sau khi giảng viên phê duyệt."
        class="status-alert"
      />

      <el-form
        ref="proposalFormRef"
        :model="proposalForm"
        :rules="proposalRules"
        label-position="top"
        :disabled="submitting"
        @submit.prevent="submitProposal"
      >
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
        <el-button type="primary" :loading="submitting" @click="submitProposal">
          Gửi đề xuất
        </el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.topics-page {
  display: flex;
  flex-direction: column;
  gap: 20px;
}

.page-header {
  display: flex;
  justify-content: space-between;
  align-items: flex-end;
  flex-wrap: wrap;
  gap: 18px;
}

.breadcrumb {
  display: flex;
  gap: 9px;
  margin-bottom: 14px;
  color: var(--app-text-muted);
  font-size: 12px;
}

.breadcrumb a {
  color: var(--app-primary);
  text-decoration: none;
}

.heading-content {
  display: flex;
  align-items: center;
  gap: 14px;
}

.heading-icon {
  width: 48px;
  height: 48px;
  display: grid;
  place-items: center;
  border-radius: 13px;
  background: var(--app-primary-light, #eef3ff);
  color: var(--app-primary);
  font-size: 21px;
}

.heading-content h1 {
  margin: 0 0 6px;
  font-size: 24px;
}

.heading-content p,
.section-heading p {
  margin: 0;
  color: var(--app-text-muted);
  font-size: 13px;
  line-height: 1.6;
}

.header-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 9px;
}

.header-actions :deep(.el-button) {
  margin: 0;
  border-radius: 9px;
}

.status-alert {
  margin-bottom: 15px;
}

.topic-section {
  padding: 22px;
}

.section-heading {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 15px;
  margin-bottom: 22px;
}

.section-label {
  color: var(--app-primary);
  font-size: 10px;
  font-weight: 750;
  letter-spacing: 1px;
  margin-bottom: 8px;
}

.section-heading h2 {
  margin: 0 0 7px;
  font-size: 20px;
}

.topic-count {
  min-width: 76px;
  text-align: center;
  padding: 10px 14px;
  background: var(--app-primary-light, #eef3ff);
  border-radius: 11px;
  color: var(--app-primary);
}

.topic-count strong {
  display: block;
  font-size: 23px;
}

.topic-count span {
  font-size: 11px;
}

.search-toolbar {
  display: flex;
  flex-wrap: wrap;
  gap: 10px;
  margin-bottom: 22px;
}

.search-toolbar .el-input {
  flex: 1 1 280px;
  max-width: 460px;
}

.search-toolbar .el-select {
  width: 180px;
}

.search-toolbar :deep(.el-input__wrapper) {
  min-height: 39px;
}

.topic-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 16px;
  min-height: 100px;
}

.topic-card {
  padding: 19px;
  min-width: 0;
  border: 1px solid var(--app-border);
  border-radius: 13px;
  background: var(--app-surface);
  cursor: pointer;
  transition: .2s ease;
}

.topic-card:hover {
  border-color: var(--app-primary);
  box-shadow: var(--app-shadow);
  transform: translateY(-2px);
}

.topic-card-top {
  display: flex;
  justify-content: space-between;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
  margin-bottom: 14px;
}

.topic-code {
  color: var(--app-primary);
  font-size: 10px;
  font-weight: 750;
  letter-spacing: .7px;
}

.topic-card h3 {
  min-height: 48px;
  margin: 0 0 17px;
  font-size: 17px;
  line-height: 1.5;
  overflow-wrap: anywhere;
}

.topic-supervisor {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 12px;
  background: var(--app-bg, #f7f8fa);
  border-radius: 10px;
  margin-bottom: 15px;
}

.supervisor-avatar {
  width: 37px;
  height: 37px;
  display: grid;
  place-items: center;
  flex-shrink: 0;
  border-radius: 50%;
  background: var(--app-primary-light, #eef3ff);
  color: var(--app-primary);
  font-weight: 750;
}

.topic-supervisor span,
.meta-item span {
  display: block;
  color: var(--app-text-muted);
  font-size: 9px;
  font-weight: 700;
  letter-spacing: .5px;
  margin-bottom: 5px;
}

.topic-supervisor strong {
  font-size: 12px;
}

.topic-meta {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 10px;
  margin-bottom: 16px;
}

.meta-item {
  padding: 11px;
  border: 1px solid var(--app-border);
  border-radius: 9px;
}

.meta-item strong {
  font-size: 13px;
}

.topic-card-footer {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding-top: 13px;
  border-top: 1px solid var(--app-border);
  color: var(--app-primary);
  font-size: 12px;
  font-weight: 650;
}

.empty-topics {
  grid-column: 1 / -1;
  padding: 25px 0;
}

.pagination-wrap {
  display: flex;
  justify-content: flex-end;
  margin-top: 22px;
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0 16px;
}

.suggestions-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(260px, 1fr));
  gap: 14px;
  max-height: 48vh;
  overflow-y: auto;
  margin-bottom: 8px;
}

.suggestion-card {
  min-width: 0;
}

.suggestion-card__head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 8px;
}

.suggestion-card__head h3 {
  margin: 0;
  overflow-wrap: anywhere;
}

.suggestion-card__notice {
  color: var(--el-color-warning-dark-2);
  font-size: 12px;
  font-weight: 700;
}

.suggestion-card__text {
  white-space: pre-wrap;
  max-height: 130px;
  overflow-y: auto;
}

.suggestion-meta {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
  margin-bottom: 10px;
}

.suggestion-card :deep(.el-button) {
  margin-top: 10px;
}

.suggestion-details {
  max-height: 180px;
  overflow-y: auto;
  margin-top: 4px;
}

.sep {
  margin: 0 8px;
}

@media (max-width: 767px) {
  .page-header {
    align-items: flex-start;
    flex-direction: column;
  }

  .header-actions {
    width: 100%;
  }

  .header-actions :deep(.el-button) {
    flex: 1;
  }

  .topic-section {
    padding: 15px;
  }

  .topic-grid {
    grid-template-columns: 1fr;
  }

  .search-toolbar {
    flex-direction: column;
  }

  .search-toolbar .el-input,
  .search-toolbar .el-select {
    width: 100%;
    max-width: none;
  }

  .search-toolbar .el-button {
    width: 100%;
    margin-left: 0;
  }

  .form-grid {
    grid-template-columns: 1fr;
  }

  .pagination-wrap {
    justify-content: center;
    overflow-x: auto;
  }
}
</style>
