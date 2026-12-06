<script setup lang="ts">
import { reactive, ref, watch } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { studentApi } from '@/api/student'
import { toApiError } from '@/api/errors'
import type { InvitationStatus, StudentInvitationDto } from '@/api/types'
import EmptyState from '@/components/EmptyState.vue'
import { formatDateTime } from '@/utils/labels'
import { INVITATION_STATUS_LABELS, INVITATION_STATUS_TAG, invitationErrorMessage } from '@/utils/studentInvitations'

const rows=ref<StudentInvitationDto[]>([]), total=ref(0), loading=ref(false), error=ref<string|null>(null), busy=ref<number|null>(null)
const query=reactive<{page:number;pageSize:number;status?:InvitationStatus}>({page:1,pageSize:10})
let sequence=0
async function load(){const request=++sequence;loading.value=true;error.value=null;try{const r=await studentApi.listInvitations(query);if(request===sequence){rows.value=r.items;total.value=r.total}}catch(reason){if(request===sequence){const e=toApiError(reason);rows.value=[];total.value=0;error.value=e.message}}finally{if(request===sequence)loading.value=false}}
function filter(){query.page=1;void load()}
async function act(value:unknown,action:'accept'|'decline'){
  const row=value as StudentInvitationDto
  try{await ElMessageBox.confirm(action==='accept'?'Chấp nhận lời mời và tham gia nhóm?':'Từ chối lời mời này?','Xác nhận',{type:action==='accept'?'success':'warning'})}catch{return}
  if(busy.value!==null)return;busy.value=row.id
  try{if(action==='accept')await studentApi.acceptInvitation(row.id);else await studentApi.declineInvitation(row.id);ElMessage.success(action==='accept'?'Đã tham gia nhóm.':'Đã từ chối lời mời.');await load()}
  catch(reason){const e=toApiError(reason);ElMessage.error(invitationErrorMessage(e.code,e.message));if(e.status===404){rows.value=rows.value.filter(x=>x.id!==row.id);total.value=Math.max(0,total.value-1)}else await load()}
  finally{busy.value=null}
}
watch(()=>query.status,filter);void load()
function statusLabel(value:unknown){return INVITATION_STATUS_LABELS[(value as StudentInvitationDto).status]}
function statusTag(value:unknown){return INVITATION_STATUS_TAG[(value as StudentInvitationDto).status]}
</script>
<template><div><div class="page-header"><div><h1>Lời mời của tôi</h1><p>Xem và phản hồi lời mời tham gia nhóm sinh viên.</p></div></div>
<section class="app-card"><div class="toolbar"><el-select v-model="query.status" clearable placeholder="Tất cả trạng thái"><el-option v-for="(label,key) in INVITATION_STATUS_LABELS" :key="key" :label="label" :value="key"/></el-select></div>
<el-alert v-if="error" type="error" show-icon :closable="false" :title="error" class="mb"><el-button size="small" @click="load">Thử lại</el-button></el-alert>
<el-table v-loading="loading" :data="rows" row-key="id"><template #empty><EmptyState v-if="!error" title="Bạn chưa có lời mời nào"/></template><el-table-column prop="className" label="Lớp" min-width="180"/><el-table-column prop="groupName" label="Nhóm" min-width="170"/><el-table-column label="Chủ đề" min-width="220"><template #default="{row}">{{ row.topicCode ? row.topicCode+' · ' : '' }}{{ row.topicTitle }}</template></el-table-column><el-table-column prop="invitedByName" label="Leader" min-width="150"/><el-table-column label="Gửi lúc" width="170"><template #default="{row}">{{formatDateTime(row.createdAt)}}</template></el-table-column><el-table-column label="Trạng thái" width="140"><template #default="{row}"><el-tag :type="statusTag(row)">{{statusLabel(row)}}</el-tag></template></el-table-column><el-table-column label="Thao tác" width="220"><template #default="{row}"><el-button v-if="row.canAccept" type="success" :loading="busy===row.id" :disabled="busy!==null" @click="act(row,'accept')">Chấp nhận</el-button><el-button v-if="row.canDecline" :disabled="busy!==null" @click="act(row,'decline')">Từ chối</el-button><RouterLink v-if="row.status==='ACCEPTED'" :to="{name:'student-my-group',params:{classId:row.classId}}">Xem nhóm</RouterLink></template></el-table-column></el-table>
<el-pagination v-if="total" v-model:current-page="query.page" v-model:page-size="query.pageSize" :total="total" :page-sizes="[10,20,50]" layout="total, sizes, prev, pager, next" @current-change="load" @size-change="query.page=1;load()"/></section></div></template>
<style scoped>.toolbar,.mb{margin-bottom:16px}.toolbar{max-width:260px}.el-pagination{margin-top:16px;justify-content:flex-end}</style>
