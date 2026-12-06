<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, ElMessageBox, type FormInstance, type FormRules } from 'element-plus'
import { Plus } from '@element-plus/icons-vue'
import { lecturerApi } from '@/api/lecturer'
import { toApiError } from '@/api/errors'
import type { GroupMemberDto, LecturerClassDto, LecturerGroupDto, LecturerGroupRole } from '@/api/types'
import { GROUP_ROLE_LABELS } from '@/utils/labels'
import { notifyError } from '@/utils/notify'
import { canManageLecturerGroups, canRemoveGroupMember, createGroupPayload, groupLeader } from '@/utils/lecturerGroups'
import { useLecturerLookup } from '@/composables/useLecturerLookup'
import EmptyState from '@/components/EmptyState.vue'

const props = defineProps<{ cls: LecturerClassDto; version: number }>()
const emit = defineEmits<{ changed: [] }>()
const router = useRouter()
const groups = ref<LecturerGroupDto[]>([])
const loading = ref(false)
const loadError = ref<string | null>(null)
const busy = ref(false)
const canManage = computed(() => canManageLecturerGroups(props.cls))
let loadSequence = 0

const createLookup = useLecturerLookup()
const memberLookup = useLecturerLookup()

async function load() {
  const classId = props.cls.id
  const request = ++loadSequence
  loading.value = true
  loadError.value = null
  try {
    const result = await lecturerApi.listGroups(classId)
    if (request !== loadSequence || classId !== props.cls.id) return
    groups.value = result
  } catch (reason) {
    if (request !== loadSequence || classId !== props.cls.id) return
    const error = toApiError(reason)
    groups.value = []
    loadError.value = error.message
    if (error.status === 404) {
      ElMessage.warning('Quyền truy cập lớp của bạn đã thay đổi.')
      await router.replace({ name: 'lecturer-classes' })
    }
  } finally {
    if (request === loadSequence) loading.value = false
  }
}

watch(() => [props.cls.id, props.version], () => {
  loadSequence++
  groups.value = []
  createLookup.clear()
  memberLookup.clear()
  void load()
}, { immediate: true })

async function confirm(message: string, title: string, ok: string) {
  try {
    await ElMessageBox.confirm(message, title, { type: 'warning', confirmButtonText: ok, cancelButtonText: 'Hủy' })
    return true
  } catch {
    return false
  }
}

async function run(groupId: number, action: () => Promise<unknown>, success: string): Promise<boolean> {
  if (busy.value) return false
  const classId = props.cls.id
  busy.value = true
  try {
    await action()
    if (classId !== props.cls.id || !groups.value.some((group) => group.id === groupId)) return false
    ElMessage.success(success)
    await load()
    emit('changed')
    return true
  } catch (reason) {
    const error = notifyError(reason)
    if (error.status === 403 || error.status === 404) {
      groups.value = []
      formOpen.value = false
      addFor.value = null
      emit('changed')
      if (error.status === 404) await router.replace({ name: 'lecturer-classes' })
    } else if (error.status === 409) {
      await load()
    }
    return false
  } finally {
    busy.value = false
  }
}

// ---------- Tạo / sửa nhóm ----------
const formOpen = ref(false)
const editingId = ref<number | null>(null)
const form = reactive({ name: '', description: '', leaderLecturerId: null as number | null })
const formRef = ref<FormInstance>()
const fieldErrors = reactive({ name: '', leaderLecturerId: '' })
const rules = computed<FormRules>(() => ({
  name: [{ required: true, whitespace: true, message: 'Vui lòng nhập tên nhóm.', trigger: 'blur' }],
  leaderLecturerId: editingId.value ? [] : [{ required: true, message: 'Vui lòng chọn trưởng nhóm giảng viên.', trigger: 'change' }],
}))

function openForm(group?: LecturerGroupDto) {
  editingId.value = group?.id ?? null
  form.name = group?.name ?? ''
  form.description = group?.description ?? ''
  form.leaderLecturerId = null
  fieldErrors.name = ''
  fieldErrors.leaderLecturerId = ''
  createLookup.clear()
  formOpen.value = true
  if (!group) void createLookup.search(props.cls.id, undefined, '')
}

async function saveForm() {
  if (busy.value || !formRef.value || !(await formRef.value.validate().catch(() => false))) return
  const classId = props.cls.id
  fieldErrors.name = ''
  fieldErrors.leaderLecturerId = ''
  busy.value = true
  try {
    if (editingId.value) {
      await lecturerApi.updateGroup(editingId.value, { name: form.name.trim(), description: form.description.trim() || null })
    } else {
      await lecturerApi.createGroup(classId, createGroupPayload(form.name, form.description, form.leaderLecturerId!))
    }
    if (classId !== props.cls.id) return
    formOpen.value = false
    ElMessage.success(editingId.value ? 'Đã cập nhật nhóm.' : 'Đã tạo nhóm giảng viên.')
    await load()
    emit('changed')
  } catch (reason) {
    const error = toApiError(reason)
    fieldErrors.name = error.fieldError('name') ?? ''
    fieldErrors.leaderLecturerId = error.fieldError('leaderLecturerId') ?? ''
    if (!fieldErrors.name && !fieldErrors.leaderLecturerId) notifyError(error)
    if (error.status === 403 || error.status === 404) emit('changed')
  } finally {
    busy.value = false
  }
}

async function toggleActive(group: LecturerGroupDto) {
  if (group.isActive && !(await confirm(`Tắt nhóm "${group.name}"? Quyền xem có được từ nhóm này sẽ bị thu hồi.`, 'Tắt nhóm', 'Tắt'))) return
  if (group.id !== groups.value.find((item) => item.id === group.id)?.id) return
  await run(group.id, () => lecturerApi.setGroupActive(group.id, !group.isActive), group.isActive ? 'Đã tắt nhóm.' : 'Đã bật nhóm.')
}

async function removeGroup(group: LecturerGroupDto) {
  if (!(await confirm(`Xóa nhóm "${group.name}"? Nhóm đã có lịch sử phân công hoặc dữ liệu sẽ không thể xóa; hãy dùng Tắt nhóm.`, 'Xóa nhóm', 'Xóa'))) return
  await run(group.id, () => lecturerApi.deleteGroup(group.id), 'Đã xóa nhóm.')
}

// ---------- Thành viên ----------
const addFor = ref<LecturerGroupDto | null>(null)
const pick = reactive<{ lecturerId: number | null; role: LecturerGroupRole }>({ lecturerId: null, role: 'SUPPORT' })

watch(() => props.cls.id, () => {
  formOpen.value = false
  addFor.value = null
})

function openAdd(group: LecturerGroupDto) {
  addFor.value = group
  pick.lecturerId = null
  pick.role = groupLeader(group) ? 'SUPPORT' : 'LEADER'
  memberLookup.clear()
  void memberLookup.search(props.cls.id, group.id, '')
}

async function addMember() {
  const group = addFor.value
  if (!group || !pick.lecturerId) return ElMessage.warning('Vui lòng chọn giảng viên.')
  if (pick.role === 'LEADER' && !(await confirm(
    groupLeader(group) ? 'Giảng viên được chọn sẽ trở thành Leader và Leader hiện tại chuyển thành Support.' : 'Phân công giảng viên được chọn làm Leader?',
    'Xác nhận Leader', 'Xác nhận'))) return
  if (await run(group.id, () => lecturerApi.addMember(group.id, pick.lecturerId!, pick.role), 'Đã thêm giảng viên vào nhóm.')) addFor.value = null
}

async function transferLeader(group: LecturerGroupDto, member: GroupMemberDto) {
  if (!(await confirm(`Chuyển quyền Leader của nhóm "${group.name}" cho "${member.fullName}"?`, 'Chuyển Leader', 'Chuyển quyền'))) return
  await run(group.id, () => lecturerApi.setMemberRole(group.id, member.lecturerId, 'LEADER'), 'Đã chuyển Leader.')
}

async function removeMember(group: LecturerGroupDto, member: GroupMemberDto) {
  if (!canRemoveGroupMember(group, member)) {
    ElMessage.warning('Hãy chuyển quyền Leader cho giảng viên khác trước khi gỡ Leader khỏi nhóm active.')
    return
  }
  if (!(await confirm(`Gỡ "${member.fullName}" khỏi nhóm "${group.name}"?`, 'Gỡ thành viên', 'Gỡ'))) return
  await run(group.id, () => lecturerApi.removeMember(group.id, member.lecturerId), 'Đã gỡ giảng viên khỏi nhóm.')
}
</script>

<template>
  <div v-loading="loading">
    <div class="bar">
      <p class="text-muted note">Đây là nhóm <strong>giảng viên</strong> phụ trách chủ đề, khác với nhóm <strong>sinh viên</strong> thực hiện chủ đề.
        <template v-if="!cls.isMainLecturer"> Chỉ giảng viên phụ trách chính được tạo nhóm và quản lý phân công.</template>
      </p>
      <el-button v-if="canManage" type="primary" :icon="Plus" @click="openForm()">Tạo nhóm giảng viên</el-button>
    </div>

    <el-alert v-if="loadError" type="error" show-icon :closable="false" :title="loadError" class="mb"><el-button size="small" @click="load">Thử lại</el-button></el-alert>
    <EmptyState v-if="!loading && !loadError && groups.length === 0" title="Chưa có nhóm giảng viên nào"
      :description="canManage ? 'Hãy tạo nhóm đầu tiên và chọn Leader.' : 'Bạn chưa thuộc nhóm active nào hoặc hiện không có quyền quản lý nhóm.'" />

    <div class="grid">
      <el-card v-for="g in groups" :key="g.id" shadow="never" class="gcard">
        <template #header>
          <div class="ghead"><div><strong>{{ g.name }}</strong>
            <el-tag v-if="!g.isActive" type="info" size="small" class="ml">Đã tắt</el-tag>
            <el-tag v-if="g.myRole" size="small" effect="plain" class="ml">{{ GROUP_ROLE_LABELS[g.myRole] }} (tôi)</el-tag>
          </div><div v-if="canManage" class="gactions">
            <el-button link type="primary" @click="openForm(g)">Sửa</el-button>
            <el-button link :type="g.isActive ? 'warning' : 'success'" @click="toggleActive(g)">{{ g.isActive ? 'Tắt' : 'Bật' }}</el-button>
            <el-button link type="danger" @click="removeGroup(g)">Xóa</el-button>
          </div></div>
        </template>
        <el-alert v-if="!groupLeader(g)" type="warning" show-icon :closable="false" title="Cần bổ sung trưởng nhóm" class="mb">
          Không tự động chọn Leader. Giảng viên chính có thể thêm thành viên với vai trò Leader hoặc chuyển một Support hiện có.
        </el-alert>
        <p v-if="g.description" class="text-muted desc">{{ g.description }}</p>
        <p class="text-muted small">{{ g.topicCount }} chủ đề · {{ g.members.length }} giảng viên</p>
        <el-table :data="g.members" size="small" :show-header="g.members.length > 0">
          <template #empty><span class="text-muted">Chưa có giảng viên trong nhóm</span></template>
          <el-table-column label="Giảng viên" min-width="170"><template #default="{ row }">{{ row.fullName }} <span class="text-muted">({{ row.lecturerCode }})</span></template></el-table-column>
          <el-table-column label="Vai trò" min-width="160"><template #default="{ row }"><el-tag :type="row.role === 'LEADER' ? 'danger' : 'info'" effect="light" size="small">{{ GROUP_ROLE_LABELS[row.role as LecturerGroupRole] }}</el-tag></template></el-table-column>
          <el-table-column v-if="canManage" label="Thao tác" min-width="180"><template #default="{ row }">
            <el-button v-if="row.role !== 'LEADER'" link type="primary" :disabled="busy" @click="transferLeader(g, row as GroupMemberDto)">Chuyển Leader</el-button>
            <el-tooltip v-if="g.isActive && row.role === 'LEADER'" content="Chuyển Leader trước khi gỡ" placement="top"><span><el-button link type="danger" disabled>Gỡ</el-button></span></el-tooltip>
            <el-button v-else link type="danger" :disabled="busy" @click="removeMember(g, row as GroupMemberDto)">Gỡ</el-button>
          </template></el-table-column>
        </el-table>
        <el-button v-if="canManage" size="small" class="addbtn" @click="openAdd(g)">+ Thêm giảng viên</el-button>
      </el-card>
    </div>

    <el-dialog v-model="formOpen" :title="editingId ? 'Sửa nhóm giảng viên' : 'Tạo nhóm giảng viên'" width="500px" :close-on-click-modal="false" align-center>
      <el-form ref="formRef" :model="form" :rules="rules" label-position="top" :disabled="busy" @submit.prevent="saveForm">
        <el-form-item label="Tên nhóm" prop="name" :error="fieldErrors.name"><el-input v-model="form.name" maxlength="150" /></el-form-item>
        <el-form-item label="Mô tả"><el-input v-model="form.description" type="textarea" :rows="3" maxlength="2000" /></el-form-item>
        <template v-if="!editingId">
          <el-alert v-if="createLookup.error.value" type="error" show-icon :closable="false" :title="createLookup.error.value" class="mb"><el-button size="small" @click="createLookup.search(cls.id, undefined, '')">Thử lại</el-button></el-alert>
          <el-form-item label="Trưởng nhóm giảng viên" prop="leaderLecturerId" :error="fieldErrors.leaderLecturerId">
            <el-select v-model="form.leaderLecturerId" filterable remote clearable :remote-method="(q: string) => createLookup.search(cls.id, undefined, q)"
              :loading="createLookup.loading.value" :disabled="!!createLookup.error.value" placeholder="Gõ tên hoặc mã giảng viên" no-data-text="Không tìm thấy giảng viên" style="width:100%">
              <el-option v-for="item in createLookup.options.value" :key="item.id" :value="item.id" :label="`${item.fullName} (${item.lecturerCode})`" />
            </el-select>
          </el-form-item>
        </template>
      </el-form>
      <template #footer><el-button :disabled="busy" @click="formOpen=false">Hủy</el-button><el-button type="primary" :loading="busy" @click="saveForm">Lưu</el-button></template>
    </el-dialog>

    <el-dialog :model-value="!!addFor" :title="`Thêm giảng viên vào nhóm ${addFor?.name ?? ''}`" width="500px" :close-on-click-modal="false" align-center @close="addFor=null">
      <el-alert v-if="memberLookup.error.value" type="error" show-icon :closable="false" :title="memberLookup.error.value" class="mb"><el-button size="small" @click="memberLookup.search(cls.id, addFor?.id, '')">Thử lại</el-button></el-alert>
      <el-form label-position="top"><el-form-item label="Giảng viên">
        <el-select v-model="pick.lecturerId" filterable remote clearable :remote-method="(q: string) => memberLookup.search(cls.id, addFor?.id, q)"
          :loading="memberLookup.loading.value" :disabled="!!memberLookup.error.value" placeholder="Gõ tên hoặc mã giảng viên" no-data-text="Không tìm thấy giảng viên" style="width:100%">
          <el-option v-for="item in memberLookup.options.value" :key="item.id" :value="item.id" :label="`${item.fullName} (${item.lecturerCode})`" />
        </el-select>
      </el-form-item><el-form-item label="Vai trò"><el-radio-group v-model="pick.role"><el-radio v-for="(label,key) in GROUP_ROLE_LABELS" :key="key" :value="key">{{ label }}</el-radio></el-radio-group>
        <p class="text-muted small full">Chọn Leader dùng một request nguyên tử; backend sẽ hạ Leader cũ thành Support.</p>
      </el-form-item></el-form>
      <template #footer><el-button :disabled="busy" @click="addFor=null">Hủy</el-button><el-button type="primary" :loading="busy" :disabled="!pick.lecturerId || !!memberLookup.error.value" @click="addMember">Thêm</el-button></template>
    </el-dialog>
  </div>
</template>

<style scoped>
.bar{display:flex;justify-content:space-between;align-items:flex-start;gap:12px;flex-wrap:wrap;margin-bottom:16px}.note{margin:0;flex:1 1 320px;font-size:13px;line-height:1.6}.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(380px,1fr));gap:16px}.ghead{display:flex;justify-content:space-between;align-items:center;gap:8px;flex-wrap:wrap}.gactions{white-space:nowrap}.ml{margin-left:8px}.desc{margin:0 0 8px;font-size:13px}.small{font-size:12px;margin:0 0 8px}.full{width:100%;margin:6px 0 0}.addbtn{margin-top:10px}.mb{margin-bottom:16px}@media(max-width:480px){.grid{grid-template-columns:1fr}}
</style>
