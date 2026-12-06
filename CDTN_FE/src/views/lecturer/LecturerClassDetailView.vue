<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { lecturerApi } from '@/api/lecturer'
import { toApiError } from '@/api/errors'
import type { ApprovalPolicy, ClassStatus, LecturerClassDto } from '@/api/types'
import { APPROVAL_POLICY_LABELS, CLASS_STATUS_LABELS, CLASS_STATUS_TAG, GROUP_ROLE_LABELS, formatDateTime } from '@/utils/labels'
import GroupsTab from './tabs/GroupsTab.vue'
import TopicsTab from './tabs/TopicsTab.vue'
import RequestsTab from './tabs/RequestsTab.vue'
import StudentGroupsTab from './tabs/StudentGroupsTab.vue'
import { facultyLabel } from '@/utils/faculties'

const props = defineProps<{ id: string }>()
const route = useRoute()
const router = useRouter()
const classId = computed(() => Number(props.id))

const cls = ref<LecturerClassDto | null>(null)
const loading = ref(false)
const loadError = ref<string | null>(null)
let loadSequence = 0

const TABS = ['groups', 'topics', 'requests', 'student-groups'] as const
type Tab = (typeof TABS)[number]
// Giữ tab đang xem trên URL (?tab=...) để tải lại trang hoặc quay lại vẫn đúng chỗ.
const tab = ref<Tab>(TABS.includes(route.query.tab as Tab) ? (route.query.tab as Tab) : 'groups')
watch(tab, (t) => void router.replace({ query: { ...route.query, tab: t } }))

/** Số liệu của tab được làm mới khi dữ liệu thay đổi ở tab khác (vd: duyệt yêu cầu làm đổi số chủ đề). */
const version = ref(0)

async function loadClass() {
  const requestedId = classId.value
  const request = ++loadSequence
  loading.value = true
  loadError.value = null
  try {
    const result = await lecturerApi.getClass(requestedId)
    if (request !== loadSequence || requestedId !== classId.value) return
    cls.value = result
  } catch (e) {
    if (request !== loadSequence || requestedId !== classId.value) return
    const error = toApiError(e)
    cls.value = null
    loadError.value = error.message
    if (error.status === 404) {
      await router.replace({ name: 'lecturer-classes' })
    }
  } finally {
    if (request === loadSequence) loading.value = false
  }
}

function changed() {
  version.value++
  void loadClass()
}

watch(classId, () => void loadClass(), { immediate: true })
</script>

<template>
  <div v-loading="loading && !cls">
    <RouterLink :to="{ name: 'lecturer-classes' }" class="back">← Lớp của tôi</RouterLink>

    <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError" class="mb">
      <el-button size="small" @click="loadClass">Thử lại</el-button>
    </el-alert>

    <template v-if="cls">
      <div class="page-header head">
        <div>
          <h1>{{ cls.name }}</h1>
          <p>{{ cls.code }} · {{ cls.semester }} · {{ cls.academicYear }}</p>
        </div>
        <el-tag :type="CLASS_STATUS_TAG[cls.status as ClassStatus]" size="large" effect="light">
          {{ CLASS_STATUS_LABELS[cls.status as ClassStatus] }}
        </el-tag>
      </div>

      <el-alert v-if="cls.status === 'CLOSED'" type="info" show-icon :closable="false" class="mb"
        title="Lớp đã đóng: chỉ xem được thông tin và lịch sử. Bạn vẫn có thể cập nhật tiến độ cho các nhóm đang thực hiện chủ đề." />

      <section class="app-card info">
        <el-descriptions :column="2" border size="small">
          <el-descriptions-item label="Khoa">{{ facultyLabel(cls) }}</el-descriptions-item>
          <el-descriptions-item label="Giảng viên phụ trách chính">{{ cls.mainLecturerName ?? 'Chưa phân công' }}</el-descriptions-item>
          <el-descriptions-item label="Vai trò của tôi">
            <el-tag v-if="cls.isMainLecturer" type="danger" effect="light">Giảng viên phụ trách chính</el-tag>
            <el-tag v-for="g in cls.myGroups" :key="g.groupId" effect="plain" class="tag">{{ g.name }} · {{ GROUP_ROLE_LABELS[g.role] }}</el-tag>
          </el-descriptions-item>
          <el-descriptions-item label="Hạn đăng ký">{{ formatDateTime(cls.registrationEnd) }}</el-descriptions-item>
          <el-descriptions-item label="Thành viên mỗi nhóm SV">{{ cls.minGroupSize }} – {{ cls.maxGroupSize }}</el-descriptions-item>
          <el-descriptions-item label="Quyền duyệt yêu cầu" :span="2">{{ APPROVAL_POLICY_LABELS[cls.approvalPolicy as ApprovalPolicy] }}</el-descriptions-item>
        </el-descriptions>
      </section>

      <section class="app-card">
        <el-tabs v-model="tab" class="tabs">
          <el-tab-pane label="Nhóm giảng viên" name="groups" lazy>
            <GroupsTab :cls="cls" :version="version" @changed="changed" />
          </el-tab-pane>
          <el-tab-pane label="Chủ đề" name="topics" lazy>
            <TopicsTab :cls="cls" :version="version" @changed="changed" />
          </el-tab-pane>
          <el-tab-pane name="requests" lazy>
            <template #label>Yêu cầu của sinh viên</template>
            <RequestsTab :cls="cls" :version="version" @changed="changed" />
          </el-tab-pane>
          <el-tab-pane label="Nhóm sinh viên & tiến độ" name="student-groups" lazy>
            <StudentGroupsTab :cls="cls" :version="version" @changed="changed" />
          </el-tab-pane>
        </el-tabs>
      </section>
    </template>
  </div>
</template>

<style scoped>
.back { display: inline-block; margin-bottom: 12px; text-decoration: none; }
.head { display: flex; justify-content: space-between; align-items: flex-start; gap: 12px; }
.info { margin-bottom: 20px; }
.mb { margin-bottom: 16px; }
.tag { margin: 2px 4px 2px 0; }
.info :deep(.el-descriptions__label) { width: 190px; }
@media (max-width: 767px) { .info :deep(.el-descriptions__label) { width: 120px; } }
</style>
