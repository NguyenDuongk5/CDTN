<script setup lang="ts">
import { computed } from 'vue'
import { CircleCheckFilled, CircleCloseFilled } from '@element-plus/icons-vue'
import { passwordRules } from '@/utils/passwordPolicy'

const props = defineProps<{ password: string; username?: string | null }>()

const rules = computed(() => passwordRules(props.password, props.username))
</script>

<template>
  <ul class="rules" aria-label="Yêu cầu mật khẩu">
    <li v-for="rule in rules" :key="rule.key" :class="{ passed: rule.passed }">
      <el-icon aria-hidden="true">
        <CircleCheckFilled v-if="rule.passed" />
        <CircleCloseFilled v-else />
      </el-icon>
      <span>{{ rule.label }}</span>
      <span class="sr-only">{{ rule.passed ? '(đạt)' : '(chưa đạt)' }}</span>
    </li>
  </ul>
</template>

<style scoped>
.rules {
  list-style: none;
  margin: 0 0 18px;
  padding: 12px 14px;
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(200px, 1fr));
  gap: 6px 16px;
  background: var(--app-bg);
  border-radius: 8px;
  font-size: 13px;
  color: var(--app-text-muted);
}

.rules li {
  display: flex;
  align-items: center;
  gap: 6px;
}

.rules li .el-icon {
  color: #c0c4cc;
}

.rules li.passed {
  color: #15803d;
}

.rules li.passed .el-icon {
  color: #16a34a;
}
</style>
