<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import {
  User,
  Phone,
  Message,
  OfficeBuilding,
  Lock,
  EditPen,
  ArrowRight,
} from '@element-plus/icons-vue'
import { useAuthStore } from '@/stores/auth'
import { toApiError, type ApiError } from '@/api/errors'
import { ROLE_TAG_TYPES, roleLabel } from '@/utils/roles'

const auth = useAuthStore()
const loading = ref(false)
const error = ref<ApiError | null>(null)
const saving = ref(false)
const formRef = ref<FormInstance>()

const form = reactive({
  fullName: '',
  phone: '',
})

const serverErrors = reactive<Record<string, string>>({})

const rules: FormRules = {
  fullName: [
    {
      required: true,
      whitespace: true,
      message: 'Vui lòng nhập họ và tên.',
      trigger: 'blur',
    },
    {
      max: 150,
      message: 'Họ và tên tối đa 150 ký tự.',
      trigger: 'blur',
    },
  ],
  phone: [
    {
      pattern: /^\+?[0-9]{8,15}$/,
      message: 'Số điện thoại phải gồm 8–15 chữ số và có thể bắt đầu bằng dấu +.',
      trigger: 'blur',
    },
  ],
}

const initials = computed(() => {
  const name = auth.user?.fullName?.trim()
  if (!name) return 'U'

  const parts = name.split(/\s+/)
  return parts.length > 1
    ? `${parts[parts.length - 2][0]}${parts[parts.length - 1][0]}`.toUpperCase()
    : name.substring(0, 2).toUpperCase()
})

const user = computed(() => auth.user)

async function load() {
  loading.value = true
  error.value = null

  try {
    const result = await auth.fetchMe()
    form.fullName = result.fullName
    form.phone = result.phone ?? ''
  } catch (e) {
    const apiError = toApiError(e)
    if (!apiError.handled) error.value = apiError
  } finally {
    loading.value = false
  }
}

function clearServerErrors() {
  for (const key of Object.keys(serverErrors)) {
    delete serverErrors[key]
  }
}

async function save() {
  if (saving.value || !formRef.value) return

  clearServerErrors()

  if (!(await formRef.value.validate().catch(() => false))) return

  saving.value = true

  try {
    const result = await auth.updateProfile({
      fullName: form.fullName.trim(),
      phone: form.phone.trim() || null,
    })

    form.fullName = result.user.fullName
    form.phone = result.user.phone ?? ''

    ElMessage.success(result.message ?? 'Cập nhật hồ sơ thành công.')
  } catch (e) {
    const apiError = toApiError(e)

    if (apiError.handled) return

    let hasFieldError = false

    for (const [field, messages] of Object.entries(apiError.fieldErrors)) {
      serverErrors[field] = messages.join(' ')
      hasFieldError = true
    }

    if (!hasFieldError) error.value = apiError
  } finally {
    saving.value = false
  }
}

onMounted(load)
</script>

<template>
  <div class="profile-page">
    <!-- Page heading -->
    <div class="page-header profile-heading">
      <div>
        <h1>Hồ sơ cá nhân</h1>
        <p>Quản lý thông tin cá nhân và bảo mật tài khoản của bạn.</p>
      </div>
    </div>

    <section v-loading="loading" class="profile-content" aria-live="polite">
      <el-alert v-if="error" type="error" show-icon :closable="false" class="profile-error" :title="error.message">
        <el-button size="small" @click="load">Thử lại</el-button>
      </el-alert>

      <template v-if="user">
        <!-- Profile hero -->
        <section class="profile-hero">
          <div class="hero-decoration hero-decoration-one"></div>
          <div class="hero-decoration hero-decoration-two"></div>

          <div class="hero-main">
            <el-avatar :size="76" class="profile-avatar">
              {{ initials }}
            </el-avatar>

            <div class="hero-info">
              <span class="hero-label">THÔNG TIN TÀI KHOẢN</span>
              <h2>{{ user.fullName }}</h2>
              <p>{{ user.email || 'Chưa cập nhật email' }}</p>

              <div class="hero-tags">
                <el-tag :type="ROLE_TAG_TYPES[user.role]" effect="light" round>
                  {{ roleLabel(user.role) }}
                </el-tag>
                <span class="account-status">
                  <span class="status-dot"></span>
                  Tài khoản của bạn
                </span>
              </div>
            </div>
          </div>

          <div class="hero-side">
            <div class="hero-side-icon">
              <el-icon>
                <Lock />
              </el-icon>
            </div>
            <div>
              <strong>CDTN</strong>
              <span>Hệ thống quản lý chuyên đề</span>
            </div>
          </div>
        </section>

        <!-- Main content -->
        <div class="profile-grid">
          <!-- Editable information -->
          <section class="profile-card">
            <div class="card-heading">
              <div class="heading-icon editable-icon">
                <el-icon>
                  <EditPen />
                </el-icon>
              </div>
              <div>
                <h3>Thông tin cá nhân</h3>
                <p>Cập nhật thông tin liên hệ của bạn.</p>
              </div>
            </div>

            <el-form ref="formRef" :model="form" :rules="rules" label-position="top" class="profile-form"
              @submit.prevent="save">
              <el-form-item label="Họ và tên" prop="fullName" :error="serverErrors.fullName">
                <el-input v-model="form.fullName" maxlength="150" show-word-limit :prefix-icon="User"
                  placeholder="Nhập họ và tên" :disabled="saving" size="large" />
              </el-form-item>

              <el-form-item label="Số điện thoại" prop="phone" :error="serverErrors.phone">
                <el-input v-model="form.phone" maxlength="20" :prefix-icon="Phone" placeholder="Ví dụ: 0912345678"
                  :disabled="saving" size="large" />
              </el-form-item>

              <div class="form-note">
                <el-icon>
                  <Lock />
                </el-icon> <span>
                  Thông tin chỉ được cập nhật sau khi bạn lưu thay đổi.
                </span>
              </div>

              <el-button type="primary" native-type="submit" :loading="saving" :disabled="saving" class="save-button"
                size="large">
                <el-icon v-if="!saving">
                  <EditPen />
                </el-icon>
                Lưu thay đổi
              </el-button>
            </el-form>
          </section>

          <!-- Readonly account information -->
          <section class="profile-card">
            <div class="card-heading">
              <div class="heading-icon account-icon">
                <el-icon>
                  <User />
                </el-icon>
              </div>
              <div>
                <h3>Thông tin tài khoản</h3>
                <p>Các thông tin quản trị được hiển thị chỉ đọc.</p>
              </div>
            </div>

            <div class="account-list">
              <div class="account-item">
                <div class="account-item-icon">
                  <el-icon>
                    <User />
                  </el-icon>
                </div>
                <div class="account-item-content">
                  <span>Tên đăng nhập</span>
                  <strong>{{ user.username }}</strong>
                </div>
              </div>

              <div class="account-item">
                <div class="account-item-icon">
                  <el-icon>
                    <Message />
                  </el-icon>
                </div>
                <div class="account-item-content">
                  <span>Email</span>
                  <strong>{{ user.email || 'Chưa cập nhật' }}</strong>
                </div>
              </div>

              <div class="account-item">
                <div class="account-item-icon">
                  <el-icon>
                    <OfficeBuilding />
                  </el-icon>
                </div>
                <div class="account-item-content">
                  <span>Khoa</span>
                  <strong>
                    {{
                      user.facultyName
                        ? `${user.facultyCode} — ${user.facultyName}`
                        : 'Chưa cập nhật'
                    }}
                  </strong>
                </div>
              </div>

              <div class="account-item">
                <div class="account-item-icon">
                  <el-icon>
                    <Lock />
                  </el-icon>
                </div>
                <div class="account-item-content">
                  <span>Vai trò hệ thống</span>
                  <strong>
                    <el-tag :type="ROLE_TAG_TYPES[user.role]" effect="light">
                      {{ roleLabel(user.role) }}
                    </el-tag>
                  </strong>
                </div>
              </div>
            </div>
          </section>
        </div>

        <!-- Security section -->
        <section class="security-card">
          <div class="security-icon">
            <el-icon>
              <Lock />
            </el-icon>
          </div>

          <div class="security-content">
            <h3>Bảo mật tài khoản</h3>
            <p>
              Để bảo vệ tài khoản, bạn nên sử dụng mật khẩu mạnh
              và thay đổi mật khẩu định kỳ.
            </p>
          </div>

          <RouterLink :to="{ name: 'change-password' }" class="security-link">
            <el-button type="primary" plain>
              Đổi mật khẩu
              <el-icon class="arrow-icon">
                <ArrowRight />
              </el-icon>
            </el-button>
          </RouterLink>
        </section>
      </template>
    </section>
  </div>
</template>

<style scoped>
.profile-page {
  width: 100%;
  max-width: 1500px;
  margin: 0 auto;
}

.profile-heading {
  margin-bottom: 24px;
}

.profile-content {
  min-height: 300px;
}

.profile-error {
  margin-bottom: 18px;
}

/* Hero */
.profile-hero {
  position: relative;
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 24px;
  overflow: hidden;
  padding: 30px 34px;
  margin-bottom: 22px;
  border-radius: 18px;
  background: linear-gradient(120deg, #172b55 0%, #244c91 58%, #356ae6 100%);
  color: white;
  box-shadow: 0 12px 30px rgba(35, 73, 145, 0.13);
}

.hero-main {
  position: relative;
  z-index: 1;
  display: flex;
  align-items: center;
  gap: 22px;
  min-width: 0;
}

.profile-avatar {
  flex-shrink: 0;
  color: #2854ad;
  background: #ffffff;
  font-size: 27px;
  font-weight: 800;
  border: 4px solid rgba(255, 255, 255, 0.25);
}

.hero-info {
  min-width: 0;
}

.hero-label {
  color: #c6d8ff;
  font-size: 11px;
  font-weight: 750;
  letter-spacing: 1.5px;
}

.hero-info h2 {
  margin: 7px 0 5px;
  color: white;
  font-size: 25px;
  font-weight: 750;
}

.hero-info p {
  margin: 0;
  color: #d7e3ff;
  font-size: 14px;
  overflow-wrap: anywhere;
}

.hero-tags {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 12px;
  margin-top: 13px;
}

.account-status {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  color: #d9e6ff;
  font-size: 12px;
}

.status-dot {
  width: 7px;
  height: 7px;
  border-radius: 50%;
  background: #79dfad;
}

.hero-side {
  position: relative;
  z-index: 1;
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 14px 18px;
  border: 1px solid rgba(255, 255, 255, 0.18);
  border-radius: 13px;
  background: rgba(255, 255, 255, 0.09);
  backdrop-filter: blur(8px);
}

.hero-side-icon {
  display: grid;
  place-items: center;
  width: 42px;
  height: 42px;
  border-radius: 11px;
  background: rgba(255, 255, 255, 0.15);
  font-size: 22px;
}

.hero-side strong,
.hero-side span {
  display: block;
}

.hero-side strong {
  font-size: 14px;
}

.hero-side span {
  margin-top: 4px;
  color: #d2dfff;
  font-size: 11px;
}

.hero-decoration {
  position: absolute;
  border: 1px solid rgba(255, 255, 255, 0.08);
  border-radius: 50%;
  pointer-events: none;
}

.hero-decoration-one {
  width: 250px;
  height: 250px;
  right: 20%;
  top: -170px;
}

.hero-decoration-two {
  width: 200px;
  height: 200px;
  right: 10%;
  bottom: -160px;
}

/* Main grid */
.profile-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 22px;
}

.profile-card {
  min-width: 0;
  padding: 26px;
  border: 1px solid var(--app-border);
  border-radius: 16px;
  background: var(--app-surface);
  box-shadow: var(--app-shadow);
}

.card-heading {
  display: flex;
  align-items: center;
  gap: 13px;
  padding-bottom: 22px;
  margin-bottom: 22px;
  border-bottom: 1px solid var(--app-border);
}

.heading-icon {
  display: grid;
  place-items: center;
  flex-shrink: 0;
  width: 44px;
  height: 44px;
  border-radius: 12px;
  font-size: 20px;
}

.editable-icon {
  color: #356ae6;
  background: #edf2ff;
}

.account-icon {
  color: #7253c7;
  background: #f1edff;
}

.card-heading h3,
.security-content h3 {
  margin: 0;
  color: var(--app-text);
  font-size: 16px;
  font-weight: 750;
}

.card-heading p {
  margin: 5px 0 0;
  color: var(--app-text-muted);
  font-size: 12px;
  line-height: 1.5;
}

/* Form */
.profile-form {
  width: 100%;
}

.profile-form :deep(.el-form-item) {
  margin-bottom: 22px;
}

.profile-form :deep(.el-form-item__label) {
  padding-bottom: 8px;
  font-size: 13px;
  font-weight: 650;
}

.profile-form :deep(.el-input__wrapper) {
  min-height: 43px;
  border-radius: 9px;
}

.form-note {
  display: flex;
  align-items: flex-start;
  gap: 8px;
  margin: 3px 0 20px;
  color: var(--app-text-muted);
  font-size: 12px;
  line-height: 1.6;
}

.form-note .el-icon {
  flex-shrink: 0;
  margin-top: 2px;
  color: #4f9a72;
  font-size: 15px;
}

.save-button {
  min-width: 150px;
  height: 42px;
  border-radius: 9px;
}

/* Account information */
.account-list {
  display: grid;
}

.account-item {
  display: flex;
  align-items: flex-start;
  gap: 13px;
  padding: 14px 0;
  border-bottom: 1px solid var(--app-border);
}

.account-item:first-child {
  padding-top: 0;
}

.account-item:last-child {
  padding-bottom: 0;
  border-bottom: none;
}

.account-item-icon {
  display: grid;
  place-items: center;
  flex-shrink: 0;
  width: 36px;
  height: 36px;
  border-radius: 10px;
  color: #5478c8;
  background: #f0f4ff;
  font-size: 17px;
}

.account-item-content {
  min-width: 0;
  padding-top: 1px;
}

.account-item-content span {
  display: block;
  margin-bottom: 5px;
  color: var(--app-text-muted);
  font-size: 12px;
}

.account-item-content strong {
  display: block;
  color: var(--app-text);
  font-size: 13px;
  font-weight: 650;
  line-height: 1.5;
  overflow-wrap: anywhere;
}

/* Security */
.security-card {
  display: flex;
  align-items: center;
  gap: 17px;
  padding: 22px 26px;
  margin-top: 22px;
  border: 1px solid #dce6fa;
  border-radius: 16px;
  background: linear-gradient(110deg, #f3f6ff, #ffffff);
}

.security-icon {
  display: grid;
  place-items: center;
  flex-shrink: 0;
  width: 48px;
  height: 48px;
  border-radius: 13px;
  color: #356ae6;
  background: #e4ecff;
  font-size: 22px;
}

.security-content {
  flex: 1;
  min-width: 0;
}

.security-content p {
  margin: 6px 0 0;
  color: var(--app-text-muted);
  font-size: 12px;
  line-height: 1.6;
}

.security-link {
  flex-shrink: 0;
  text-decoration: none;
}

.security-link :deep(.el-button) {
  height: 40px;
  border-radius: 9px;
}

.arrow-icon {
  margin-left: 7px;
}

/* Responsive */
@media (max-width: 1050px) {
  .hero-side {
    display: none;
  }

  .profile-grid {
    grid-template-columns: 1fr;
  }
}

@media (max-width: 640px) {
  .profile-heading {
    margin-bottom: 17px;
  }

  .profile-hero {
    padding: 23px 18px;
    border-radius: 14px;
  }

  .hero-main {
    align-items: flex-start;
    gap: 14px;
  }

  .profile-avatar {
    width: 58px;
    height: 58px;
    font-size: 21px;
  }

  .hero-info h2 {
    font-size: 19px;
  }

  .hero-info p {
    font-size: 12px;
  }

  .profile-card {
    padding: 19px 16px;
  }

  .card-heading {
    padding-bottom: 17px;
    margin-bottom: 18px;
  }

  .security-card {
    align-items: flex-start;
    flex-wrap: wrap;
    padding: 19px 16px;
  }

  .security-content {
    flex-basis: calc(100% - 70px);
  }

  .security-link {
    width: 100%;
  }

  .security-link :deep(.el-button) {
    width: 100%;
  }
}
</style>
