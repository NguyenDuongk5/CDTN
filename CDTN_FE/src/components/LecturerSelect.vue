<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { adminApi } from '@/api/admin'
import { notifyError } from '@/utils/notify'

const model = defineModel<number | null>({ default: null })
const props = defineProps<{ initialLabel?: string | null; disabled?: boolean }>()

interface Option {
  id: number
  label: string
}

const options = ref<Option[]>([])
const loading = ref(false)
let requestSeq = 0

async function search(keyword: string) {
  const seq = ++requestSeq
  loading.value = true
  try {
    // Chỉ cho chọn giảng viên còn hoạt động.
    const res = await adminApi.listLecturers({ keyword, isActive: true, pageSize: 20 })
    if (seq !== requestSeq) return
    const list = res.items.map((l) => ({ id: l.id, label: `${l.fullName} (${l.lecturerCode})` }))
    // Giữ lại lựa chọn hiện tại để nhãn không biến mất khi kết quả tìm kiếm không còn chứa nó.
    const current = options.value.find((o) => o.id === model.value)
    options.value = current && !list.some((o) => o.id === current.id) ? [current, ...list] : list
  } catch (e) {
    notifyError(e)
  } finally {
    if (seq === requestSeq) loading.value = false
  }
}

onMounted(() => {
  if (model.value && props.initialLabel) options.value = [{ id: model.value, label: props.initialLabel }]
  void search('')
})
</script>

<template>
  <el-select
    v-model="model"
    filterable
    remote
    clearable
    :remote-method="search"
    :loading="loading"
    :disabled="disabled"
    placeholder="Gõ tên hoặc mã giảng viên để tìm"
    no-data-text="Không tìm thấy giảng viên"
    loading-text="Đang tìm…"
    style="width: 100%"
  >
    <el-option v-for="o in options" :key="o.id" :label="o.label" :value="o.id" />
  </el-select>
</template>
