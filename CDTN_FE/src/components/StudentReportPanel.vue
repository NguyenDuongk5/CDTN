<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref } from 'vue'
import { ElMessage } from 'element-plus'
import { renderAsync } from 'docx-preview'
import { studentApi } from '@/api/student'
import { apiClient } from '@/api/http'
import { toApiError } from '@/api/errors'
import type { ReportDto, ReportVersionDto } from '@/api/types'

const props = defineProps<{ classId: number; groupId: number; isLeader: boolean }>()
const report = ref<ReportDto | null>(null)
const loading = ref(false)
const uploading = ref(false)
const previewLoading = ref(false)
const previewUrl = ref<string | null>(null)
const previewMode = ref<'pdf' | 'docx' | null>(null)
const docxContainer = ref<HTMLElement | null>(null)
let previewRequest = 0

const versions = computed(() => report.value?.versions ?? [])
const asVersion = (value: unknown) => value as ReportVersionDto

async function load() {
  loading.value = true
  try { report.value = await studentApi.getReport(props.classId, props.groupId) }
  catch (error) { ElMessage.error(toApiError(error).message) }
  finally { loading.value = false }
}

async function upload(file: File) {
  uploading.value = true
  try {
    report.value = await studentApi.uploadReport(props.classId, props.groupId, file)
    ElMessage.success('Đã nộp báo cáo.')
  } catch (error) { ElMessage.error(toApiError(error).message) }
  finally { uploading.value = false }
}

async function handleChange(uploadFile: { raw?: File }) {
  if (uploadFile.raw) await upload(uploadFile.raw)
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
      ? studentApi.reportPreviewUrl(props.classId, props.groupId, version.id)
      : studentApi.reportDownloadUrl(props.classId, props.groupId, version.id)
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
    const response = await apiClient.get(studentApi.reportDownloadUrl(props.classId, props.groupId, version.id), { responseType: 'blob' })
    const objectUrl = URL.createObjectURL(response.data as Blob)
    const link = document.createElement('a')
    link.href = objectUrl
    link.download = version.originalFileName
    link.click()
    setTimeout(() => URL.revokeObjectURL(objectUrl), 0)
  } catch (error) { ElMessage.error(toApiError(error).message) }
}

onMounted(load)
onBeforeUnmount(closePreview)
</script>

<template>
  <section class="app-card report-panel" v-loading="loading">
    <div class="title-row">
      <div><h2>Báo cáo chuyên đề</h2><p>Phiên bản và nhận xét của giảng viên.</p></div>
      <el-upload v-if="isLeader" :auto-upload="false" :show-file-list="false" accept=".pdf,.doc,.docx" :disabled="uploading" :on-change="handleChange">
        <el-button type="primary" :loading="uploading">{{ report?.latestVersion ? 'Nộp phiên bản mới' : 'Nộp báo cáo' }}</el-button>
      </el-upload>
    </div>
    <el-alert v-if="report?.latestVersion && report.latestVersion.reviews.some(review => review.result === 'PASS')" type="success" :closable="false" title="Phiên bản mới nhất đã đạt; bạn vẫn có thể nộp phiên bản mới." />
    <div v-if="report?.latestVersion" class="latest-report">
      <div><span class="eyebrow">Phiên bản mới nhất</span><h3>V{{ report.latestVersion.version }} · {{ report.latestVersion.originalFileName }}</h3><p>{{ new Date(report.latestVersion.uploadedAt).toLocaleString('vi-VN') }}</p></div>
      <div class="latest-report__actions"><el-tag v-if="report.latestVersion.reviews[0]" :type="report.latestVersion.reviews[0].result === 'PASS' ? 'success' : 'danger'">{{ report.latestVersion.reviews[0].result === 'PASS' ? 'Đạt' : 'Chưa đạt' }}</el-tag><el-tag v-else type="info">Chờ đánh giá</el-tag><el-button size="small" type="primary" @click="preview(report.latestVersion)">Xem phiên bản mới nhất</el-button></div>
    </div>
    <el-empty v-if="!versions.length && !loading" description="Chưa có báo cáo" />
    <el-table v-else :data="versions" row-key="id">
      <el-table-column prop="version" label="Phiên bản" width="110"><template #default="{ row }">V{{ row.version }}</template></el-table-column>
      <el-table-column prop="originalFileName" label="Tệp" />
      <el-table-column prop="fileSize" label="Dung lượng" width="130" />
      <el-table-column label="Đánh giá"><template #default="{ row }"><el-tag v-if="row.reviews[0]" :type="row.reviews[0].result === 'PASS' ? 'success' : 'danger'">{{ row.reviews[0].result }}</el-tag><span v-else>Chưa đánh giá</span></template></el-table-column>
      <el-table-column label="Thao tác" width="240"><template #default="{ row }"><el-button link @click="preview(asVersion(row))">Xem tài liệu</el-button><el-button link @click="download(asVersion(row))">Tải xuống</el-button></template></el-table-column>
      <el-table-column label="Nhận xét"><template #default="{ row }"><div v-for="review in row.reviews" :key="review.id">{{ review.reviewerName }}: {{ review.comment }}</div></template></el-table-column>
    </el-table>
    <div v-if="previewMode || previewLoading" class="preview-panel" v-loading="previewLoading">
      <div class="preview-toolbar"><span>Xem trước: {{ previewMode === 'docx' ? 'Word' : 'PDF' }}</span><el-button @click="closePreview">Đóng</el-button></div>
      <iframe v-if="previewMode === 'pdf' && previewUrl" class="report-preview" :src="previewUrl" title="Xem trước báo cáo" />
      <div v-if="previewMode === 'docx'" ref="docxContainer" class="docx-preview-container" />
    </div>
  </section>
</template>

<style scoped>
.report-panel{margin-top:16px}.title-row{display:flex;justify-content:space-between;align-items:center;gap:12px}.latest-report{display:flex;justify-content:space-between;align-items:center;gap:16px;margin:18px 0;padding:16px;border:1px solid var(--app-border);border-radius:12px;background:var(--app-primary-soft)}.latest-report h3{margin:4px 0;color:var(--app-text);font-size:16px}.latest-report p{margin:0;color:var(--app-text-muted);font-size:12px}.eyebrow{color:var(--app-primary);font-size:11px;font-weight:700;letter-spacing:.06em;text-transform:uppercase}.latest-report__actions{display:flex;align-items:center;gap:10px;flex-wrap:wrap}.preview-panel{margin-top:16px;border:1px solid var(--el-border-color);min-height:120px}.preview-toolbar{display:flex;justify-content:space-between;align-items:center;padding:8px 12px;border-bottom:1px solid var(--el-border-color)}.report-preview{border:0;width:100%;height:720px;display:block}.docx-preview-container{max-height:720px;overflow:auto;padding:16px;background:#f5f7fa}.docx-preview-container :deep(.docx-wrapper){padding:16px 0}@media (max-width:600px){.latest-report{align-items:flex-start;flex-direction:column}.latest-report__actions{width:100%}}
</style>
