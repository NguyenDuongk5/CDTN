<script setup lang="ts">
import { ElMessage } from 'element-plus'

defineProps<{ modelValue: boolean; username: string; password: string }>()
const emit = defineEmits<{ 'update:modelValue': [value: boolean] }>()

async function copy(text: string) {
  try {
    await navigator.clipboard.writeText(text)
    ElMessage.success('Đã sao chép mật khẩu.')
  } catch {
    ElMessage.warning('Không thể sao chép tự động. Hãy chọn và sao chép thủ công.')
  }
}
</script>

<template>
  <el-dialog
    :model-value="modelValue"
    title="Mật khẩu tạm"
    width="440px"
    :close-on-click-modal="false"
    @update:model-value="emit('update:modelValue', $event)"
  >
    <el-alert
      type="warning"
      show-icon
      :closable="false"
      title="Mật khẩu chỉ hiển thị một lần. Hệ thống không lưu bản gốc nên không thể xem lại. Hãy chuyển cho người dùng ngay."
    />
    <el-descriptions :column="1" border class="info">
      <el-descriptions-item label="Tên đăng nhập">{{ username }}</el-descriptions-item>
      <el-descriptions-item label="Mật khẩu tạm"><code class="pwd">{{ password }}</code></el-descriptions-item>
    </el-descriptions>
    <p class="text-muted note">Người dùng sẽ bị yêu cầu đổi mật khẩu ở lần đăng nhập đầu tiên.</p>
    <template #footer>
      <el-button @click="copy(password)">Sao chép mật khẩu</el-button>
      <el-button type="primary" @click="emit('update:modelValue', false)">Đã ghi lại, đóng</el-button>
    </template>
  </el-dialog>
</template>

<style scoped>
.info {
  margin-top: 16px;
}
.pwd {
  font-size: 18px;
  font-weight: 700;
  letter-spacing: 1px;
  user-select: all;
}
.note {
  font-size: 13px;
  margin: 12px 0 0;
}
</style>
