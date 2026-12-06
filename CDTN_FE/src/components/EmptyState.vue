<script setup lang="ts">
defineProps<{ title: string; description?: string }>()
</script>

<template>
  <div class="empty-state" role="status">
    <el-empty :image-size="96" :description="title">
      <p v-if="description" class="empty-state__desc">{{ description }}</p>
      <slot />
    </el-empty>
  </div>
</template>

<style scoped>
.empty-state :deep(.el-empty) {
  padding: 24px 0;
}

.empty-state :deep(.el-empty__description p) {
  font-size: 15px;
  color: var(--app-text);
  font-weight: 500;
}

.empty-state__desc {
  margin: 0 auto 8px;
  max-width: 460px;
  color: var(--app-text-muted);
  font-size: 13px;
  line-height: 1.6;
}
</style>
