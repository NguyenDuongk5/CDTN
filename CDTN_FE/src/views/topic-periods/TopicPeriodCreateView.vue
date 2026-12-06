<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { topicPeriodApi } from '@/api/topicPeriods'
import { toApiError } from '@/api/errors'
import type { CreateTopicPeriodPayload } from '@/api/types'
import { useAuthStore } from '@/stores/auth'
import { localDateToUtcIso, validateTopicPeriodForm } from '@/utils/topicPeriods'
import { notifyError } from '@/utils/notify'

const auth = useAuthStore()
const router = useRouter()
const saving = ref(false)
const profileLoading = ref(false)
const form = reactive({
  name: '',
  description: '',
  scope: 'PUBLIC' as 'PUBLIC' | 'FACULTY',
  maxMember: 1,
  allowProposal: true,
  period: null as [Date, Date] | null,
})
const errors = reactive<Record<string, string>>({})
const hasFaculty = computed(() => auth.user?.facultyId != null)
const facultyLabel = computed(() => {
  const user = auth.user
  if (!user?.facultyId) return 'Chưa được gán khoa'
  return user.facultyCode && user.facultyName ? `${user.facultyCode} — ${user.facultyName}` : user.facultyName ?? `Khoa #${user.facultyId}`
})

function clearErrors() {
  for (const key of Object.keys(errors)) delete errors[key]
}

function selectFacultyScope() {
  if (!hasFaculty.value) form.scope = 'PUBLIC'
}

async function save() {
  if (saving.value) return
  clearErrors()
  Object.assign(errors, validateTopicPeriodForm(form))
  if (form.scope === 'FACULTY' && !hasFaculty.value)
    errors.scope = 'Tài khoản chưa có khoa. Vui lòng liên hệ Admin để được cập nhật.'
  if (Object.keys(errors).length > 0) return

  const [start, end] = form.period!
  const payload: CreateTopicPeriodPayload = {
    name: form.name.trim(),
    description: form.description.trim() || null,
    isPublic: form.scope === 'PUBLIC',
    maxMember: form.maxMember,
    allowProposal: form.allowProposal,
    startDate: localDateToUtcIso(start),
    endDate: localDateToUtcIso(end),
  }
  saving.value = true
  try {
    const created = await topicPeriodApi.create(payload)
    ElMessage.success('Đã tạo đợt đăng ký đề tài.')
    await router.push({ name: 'topic-period-detail', params: { id: created.id } })
  } catch (error) {
    const apiError = toApiError(error)
    if (apiError.handled) return
    if (Object.keys(apiError.fieldErrors).length > 0) {
      for (const [field, messages] of Object.entries(apiError.fieldErrors))
        if (messages[0]) errors[field === 'endDate' || field === 'startDate' ? 'period' : field] = messages[0]
    }
    if (Object.keys(errors).length === 0) notifyError(apiError)
  } finally {
    saving.value = false
  }
}

onMounted(async () => {
  if (auth.role !== 'LECTURER') return
  profileLoading.value = true
  try { await auth.fetchMe() } catch { /* session data remains usable; create API is authoritative */ }
  finally { profileLoading.value = false }
})
</script>

<template>
  <div>
    <RouterLink :to="{ name: 'topic-periods' }" class="back">← Danh sách đợt đăng ký</RouterLink>
    <div class="page-header">
      <h1>Tạo đợt đăng ký đề tài</h1>
      <p>Owner được xác định từ tài khoản đang đăng nhập.</p>
    </div>

    <section class="app-card form-card" v-loading="profileLoading">
      <el-form :model="form" label-position="top" :disabled="saving" @submit.prevent="save">
        <el-form-item label="Tên đợt" :error="errors.name">
          <el-input v-model="form.name" maxlength="200" show-word-limit />
        </el-form-item>
        <el-form-item label="Mô tả" :error="errors.description">
          <el-input v-model="form.description" type="textarea" :rows="4" maxlength="2000" show-word-limit />
        </el-form-item>
        <el-form-item label="Phạm vi" :error="errors.scope">
          <el-radio-group v-model="form.scope" @change="selectFacultyScope">
            <el-radio value="PUBLIC">Công khai — mọi khoa</el-radio>
            <el-radio value="FACULTY" :disabled="!hasFaculty">Theo khoa của tôi</el-radio>
          </el-radio-group>
          <div class="scope-note text-muted">
            <template v-if="hasFaculty">Khoa hiện tại: {{ facultyLabel }}</template>
            <template v-else>Tài khoản chưa có khoa. Bạn vẫn có thể tạo đợt Public; liên hệ Admin nếu cần tạo đợt theo khoa.</template>
          </div>
        </el-form-item>
        <div class="grid2">
          <el-form-item label="Số thành viên tối đa" :error="errors.maxMember">
            <el-input-number v-model="form.maxMember" :min="1" :max="100000" controls-position="right" />
          </el-form-item>
          <el-form-item label="Đề xuất đề tài">
            <el-switch v-model="form.allowProposal" active-text="Cho phép" inactive-text="Không cho phép" />
          </el-form-item>
        </div>
        <el-form-item label="Thời gian đăng ký (giờ địa phương)" :error="errors.period">
          <el-date-picker v-model="form.period" type="datetimerange" range-separator="đến"
            start-placeholder="Bắt đầu" end-placeholder="Kết thúc" format="DD/MM/YYYY HH:mm"
            :clearable="true" style="width: 100%" />
        </el-form-item>
        <div class="actions">
          <RouterLink :to="{ name: 'topic-periods' }"><el-button :disabled="saving">Hủy</el-button></RouterLink>
          <el-button type="primary" :loading="saving" :disabled="saving" @click="save">Tạo đợt</el-button>
        </div>
      </el-form>
    </section>
  </div>
</template>

<style scoped>
.back { display: inline-block; margin-bottom: 12px; text-decoration: none; }
.form-card { max-width: 760px; }
.grid2 { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; }
.scope-note { width: 100%; margin-top: 8px; font-size: 13px; }
.actions { display: flex; justify-content: flex-end; gap: 10px; margin-top: 8px; }
@media (max-width: 600px) { .grid2 { grid-template-columns: 1fr; gap: 0; } }
</style>
