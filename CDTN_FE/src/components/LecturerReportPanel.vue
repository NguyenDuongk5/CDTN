<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { renderAsync } from 'docx-preview'
import { lecturerApi } from '@/api/lecturer'
import { apiClient } from '@/api/http'
import { toApiError } from '@/api/errors'
import type { ReportDto, ReportReviewResult, ReportVersionDto } from '@/api/types'

const props = defineProps<{ classId: number; groupId: number }>()
const report = ref<ReportDto | null>(null)
const selected = ref<ReportVersionDto | null>(null)
const result = ref<ReportReviewResult>('PASS')
const comment = ref('')
const saving = ref(false)
const previewLoading = ref(false)
const previewUrl = ref<string | null>(null)
const previewMode = ref<'pdf' | 'docx' | null>(null)
const docxContainer = ref<HTMLElement | null>(null)
let previewRequest = 0

async function load() {
  try {
    report.value = await lecturerApi.getReport(props.classId, props.groupId)
    selected.value = report.value.latestVersion
  } catch (error) { ElMessage.error(toApiError(error).message) }
}

function closePreview() {
  previewRequest += 1
  if (previewUrl.value) URL.revokeObjectURL(previewUrl.value)
  previewUrl.value = null
  previewMode.value = null
  previewLoading.value = false
  if (docxContainer.value) docxContainer.value.replaceChildren()
}

function isPdf(version: ReportVersionDto) {
  return version.contentType?.toLowerCase().includes('pdf') || version.originalFileName.toLowerCase().endsWith('.pdf')
}

function isDocx(version: ReportVersionDto) {
  return version.contentType?.toLowerCase().includes('wordprocessingml') || version.originalFileName.toLowerCase().endsWith('.docx')
}

async function preview(version: ReportVersionDto) {
  if (!isPdf(version) && !isDocx(version)) {
    ElMessage.warning('Định dạng DOC chưa hỗ trợ xem trực tiếp. Vui lòng chuyển sang DOCX hoặc PDF.')
    return
  }

  const request = ++previewRequest
  closePreview()
  previewRequest = request
  previewLoading.value = true
  try {
    const endpoint = isPdf(version)
      ? lecturerApi.reportPreviewUrl(props.classId, props.groupId, version.id)
      : lecturerApi.reportDownloadUrl(props.classId, props.groupId, version.id)
    const response = await apiClient.get(endpoint, { responseType: 'blob' })
    if (request !== previewRequest) return
    if (isPdf(version)) {
      previewUrl.value = URL.createObjectURL(response.data as Blob)
      previewMode.value = 'pdf'
    } else {
      previewMode.value = 'docx'
      await nextTick()
      if (request !== previewRequest || !docxContainer.value) return
      await renderAsync(response.data as Blob, docxContainer.value, undefined, { className: 'docx-preview' })
    }
  } catch (error) {
    if (request === previewRequest) ElMessage.error(`Không thể xem tài liệu: ${toApiError(error).message}`)
  } finally {
    if (request === previewRequest) previewLoading.value = false
  }
}

async function download(version: ReportVersionDto) {
  try {
    const response = await apiClient.get(lecturerApi.reportDownloadUrl(props.classId, props.groupId, version.id), { responseType: 'blob' })
    const objectUrl = URL.createObjectURL(response.data as Blob)
    const link = document.createElement('a')
    link.href = objectUrl
    link.download = version.originalFileName
    link.click()
    setTimeout(() => URL.revokeObjectURL(objectUrl), 0)
  } catch (error) { ElMessage.error(toApiError(error).message) }
}

async function submitReview() {
  if (!selected.value || !comment.value.trim()) { ElMessage.warning('Nhận xét là bắt buộc.'); return }
  try {
    await ElMessageBox.confirm('Xác nhận lưu đánh giá cho đúng phiên bản đang chọn?', 'Xác nhận đánh giá', { type: 'warning' })
    saving.value = true
    await lecturerApi.reviewReport(props.classId, props.groupId, selected.value.id, { result: result.value, comment: comment.value })
    ElMessage.success('Đã lưu đánh giá.')
    comment.value = ''
    await load()
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') ElMessage.error(toApiError(error).message)
  } finally { saving.value = false }
}

onMounted(load)
onBeforeUnmount(closePreview)
</script>

<template>
  <section class="app-card report-panel">
    <div class="title-row"><div><h2>Báo cáo nhóm</h2><p>Chọn phiên bản để xem và đánh giá.</p></div></div>
    <el-empty v-if="!report?.versions.length" description="Nhóm chưa nộp báo cáo" />
    <template v-else>
      <el-select v-model="selected" value-key="id" placeholder="Chọn phiên bản" class="version-select"><el-option v-for="version in report.versions" :key="version.id" :label="`V${version.version} · ${version.originalFileName}`" :value="version" /></el-select>
      <el-button v-if="selected" @click="preview(selected)">Xem tài liệu</el-button><el-button v-if="selected" @click="download(selected)">Tải xuống</el-button>
      <div v-if="selected" class="selected-report"><div><span class="eyebrow">Phiên bản đang chọn</span><h3>V{{ selected.version }} · {{ selected.originalFileName }}</h3><p>{{ new Date(selected.uploadedAt).toLocaleString('vi-VN') }}</p></div><el-tag v-if="selected.reviews[0]" :type="selected.reviews[0].result === 'PASS' ? 'success' : 'danger'">{{ selected.reviews[0].result === 'PASS' ? 'Đạt' : 'Chưa đạt' }}</el-tag><el-tag v-else type="info">Chờ đánh giá</el-tag></div>
      <el-descriptions v-if="selected" :column="2" border class="details"><el-descriptions-item label="Phiên bản">V{{ selected.version }}</el-descriptions-item><el-descriptions-item label="Tệp">{{ selected.originalFileName }}</el-descriptions-item></el-descriptions>
      <el-table v-if="selected" :data="selected.reviews" class="details"><el-table-column prop="result" label="Kết quả"/><el-table-column prop="comment" label="Nhận xét"/><el-table-column prop="reviewerName" label="Người đánh giá"/></el-table>
      <div v-if="selected" class="review-form"><el-radio-group v-model="result"><el-radio value="PASS">Đạt</el-radio><el-radio value="NOT_PASS">Chưa đạt</el-radio></el-radio-group><el-input v-model="comment" type="textarea" :rows="4" maxlength="4000" show-word-limit placeholder="Nhập nhận xét bắt buộc"/><el-button type="primary" :loading="saving" @click="submitReview">Lưu đánh giá</el-button></div>
      <div v-if="previewMode || previewLoading" class="preview-panel" v-loading="previewLoading">
        <div class="preview-toolbar"><span>Xem trước: {{ previewMode === 'docx' ? 'Word' : 'PDF' }}</span><el-button @click="closePreview">Đóng</el-button></div>
        <iframe v-if="previewMode === 'pdf' && previewUrl" class="report-preview" :src="previewUrl" title="Xem trước báo cáo" />
        <div v-if="previewMode === 'docx'" ref="docxContainer" class="docx-preview-container" />
      </div>
    </template>
  </section>
</template>

<style scoped>
.report-panel{margin-top:16px}.title-row{display:flex;justify-content:space-between}.version-select{min-width:320px;margin:12px 12px 12px 0}.selected-report{display:flex;justify-content:space-between;align-items:center;gap:12px;margin-top:14px;padding:14px;border:1px solid var(--app-border);border-radius:12px;background:var(--app-primary-soft)}.selected-report h3{margin:4px 0;color:var(--app-text);font-size:15px}.selected-report p{margin:0;color:var(--app-text-muted);font-size:12px}.eyebrow{color:var(--app-primary);font-size:11px;font-weight:700;letter-spacing:.06em;text-transform:uppercase}.details,.review-form{margin-top:16px}.review-form{display:grid;gap:12px;max-width:720px}.preview-panel{margin-top:16px;border:1px solid var(--el-border-color);min-height:120px}.preview-toolbar{display:flex;justify-content:space-between;align-items:center;padding:8px 12px;border-bottom:1px solid var(--el-border-color)}.report-preview{border:0;width:100%;height:720px;display:block}.docx-preview-container{max-height:720px;overflow:auto;padding:16px;background:#f5f7fa}.docx-preview-container :deep(.docx-wrapper){padding:16px 0}@media (max-width:600px){.selected-report{align-items:flex-start;flex-direction:column}}
</style>
