
<script setup lang="ts">
import { reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import type { FormInstance, FormRules } from 'element-plus'
import { Lock, User } from '@element-plus/icons-vue'
import { useAuthStore } from '@/stores/auth'
import { toApiError } from '@/api/errors'
import { ErrorCodes, type LoginPayload } from '@/api/types'
import { postLoginTarget } from '@/router/guard'

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()

const formRef = ref<FormInstance>()
const form = reactive<LoginPayload>({ username: '', password: '' })
const submitting = ref(false)
const errorMessage = ref<string | null>(null)
const errorType = ref<'error' | 'warning'>('error')

const rules: FormRules<LoginPayload> = {
  username: [
    { required: true, whitespace: true, message: 'Vui lòng nhập tên đăng nhập.', trigger: 'blur' },
    { max: 50, message: 'Tên đăng nhập tối đa 50 ký tự.', trigger: 'blur' },
  ],
  password: [
    { required: true, message: 'Vui lòng nhập mật khẩu.', trigger: 'blur' },
    { max: 128, message: 'Mật khẩu quá dài.', trigger: 'blur' },
  ],
}

async function onSubmit() {
  if (submitting.value || !formRef.value) return
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid || !form.username.trim() || !form.password) return

  submitting.value = true
  errorMessage.value = null
  try {
    await auth.login({ username: form.username.trim(), password: form.password })
    const target = postLoginTarget(route.query.redirect, auth.snapshot(), (p) => router.resolve(p))
    await router.replace(target)
  } catch (error) {
    const e = toApiError(error)
    form.password = ''
    errorType.value = e.code === ErrorCodes.INVALID_CREDENTIALS || e.code === ErrorCodes.ACCOUNT_LOCKED ? 'error' : 'warning'
    errorMessage.value = e.allFieldMessages()[0] ?? e.message
  } finally {
    submitting.value = false
  }
}
</script>

<template>
  <section class="login" aria-labelledby="login-title">

    <!-- Heading -->
    <div class="login__welcome">
      <div class="login__eyebrow">
        <span class="welcome-dot"></span>
        WELCOME BACK
      </div>

      <h1 id="login-title">
        Chào mừng
        <span>quay trở lại!</span>
      </h1>

      <p class="login__subtitle">
        Đăng nhập để tiếp tục quản lý và theo dõi
        chuyên đề tốt nghiệp của bạn.
      </p>
    </div>

    <!-- Security badge -->
    <div class="login__security">
      <span class="security-icon">✦</span>
      <span>Đăng nhập an toàn và bảo mật</span>
    </div>

    <!-- Error messages -->
    <el-alert
      v-if="auth.bootError && !errorMessage"
      type="warning"
      show-icon
      :closable="false"
      class="login__alert"
      :title="auth.bootError.message"
    />

    <el-alert
      v-if="errorMessage"
      :type="errorType"
      show-icon
      :closable="false"
      class="login__alert"
      role="alert"
      :title="errorMessage"
    />

    <!-- Login form -->
    <el-form
      ref="formRef"
      :model="form"
      :rules="rules"
      label-position="top"
      size="large"
      :disabled="submitting"
      @submit.prevent="onSubmit"
      class="login__form"
    >

      <el-form-item label="Tên đăng nhập" prop="username">
        <el-input
          v-model="form.username"
          :prefix-icon="User"
          autocomplete="username"
          placeholder="Nhập tên đăng nhập của bạn"
          maxlength="50"
          autofocus
          class="login__input"
        />
      </el-form-item>

      <el-form-item label="Mật khẩu" prop="password">
        <el-input
          v-model="form.password"
          :prefix-icon="Lock"
          type="password"
          show-password
          autocomplete="current-password"
          placeholder="Nhập mật khẩu của bạn"
          maxlength="128"
          class="login__input"
          @keyup.enter="onSubmit"
        />
      </el-form-item>

      <el-button
        type="primary"
        native-type="submit"
        class="login__submit"
        :loading="submitting"
      >
        <span>
          {{ submitting ? 'Đang xác thực tài khoản...' : 'Đăng nhập hệ thống' }}
        </span>
        <span v-if="!submitting" class="submit-arrow">→</span>
      </el-button>

    </el-form>

    <!-- Help -->
    <div class="login__help">
      <div class="help-divider">
        <span></span>
        <i>HỖ TRỢ TÀI KHOẢN</i>
        <span></span>
      </div>

      <p>
        Quên mật khẩu hoặc chưa có tài khoản?
      </p>
      <p class="help-contact">
        Vui lòng liên hệ quản trị viên hệ thống.
      </p>
    </div>

    <div class="login__bottom">
      <span class="bottom-dot"></span>
      HỆ THỐNG QUẢN LÝ CHUYÊN ĐỀ TỐT NGHIỆP
    </div>

  </section>
</template>

<style scoped>
/* ================= MAIN CARD ================= */

.login {
  position: relative;
  width: 100%;
  max-width: 450px;
  padding: 42px 40px;
  border: 1px solid rgba(255,255,255,.85);
  border-radius: 25px;
  background: rgba(255,255,255,.76);
  box-shadow:
    0 25px 80px rgba(39,56,104,.09),
    0 3px 12px rgba(39,56,104,.035),
    inset 0 1px 0 rgba(255,255,255,.9);
  backdrop-filter: blur(22px);
  animation: loginAppear .7s cubic-bezier(.2,.8,.2,1) both;
}

@keyframes loginAppear {
  from {
    opacity: 0;
    transform: translateY(24px) scale(.98);
  }
  to {
    opacity: 1;
    transform: translateY(0) scale(1);
  }
}

/* ================= HEADING ================= */

.login__eyebrow {
  display: flex;
  align-items: center;
  gap: 9px;
  margin-bottom: 17px;
  color: #6276a4;
  font-size: 10px;
  font-weight: 800;
  letter-spacing: 2.2px;
}

.welcome-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: #39bba0;
  box-shadow: 0 0 12px rgba(57,187,160,.45);
}

.login__welcome h1 {
  margin: 0;
  color: #263858;
  font-size: clamp(30px, 3vw, 38px);
  font-weight: 800;
  letter-spacing: -1.4px;
  line-height: 1.25;
}

.login__welcome h1 span {
  display: block;
  color: #526ca9;
}

.login__subtitle {
  margin: 15px 0 25px;
  color: #8490a5;
  font-size: 13px;
  line-height: 1.8;
}

/* ================= SECURITY ================= */

.login__security {
  display: flex;
  align-items: center;
  gap: 9px;
  width: fit-content;
  margin-bottom: 28px;
  padding: 9px 13px;
  border: 1px solid rgba(69,160,135,.13);
  border-radius: 9px;
  background: rgba(65,183,145,.07);
  color: #398c78;
  font-size: 11px;
  font-weight: 600;
}

.security-icon {
  font-size: 14px;
}

/* ================= FORM ================= */

.login__form {
  width: 100%;
}

.login__form :deep(.el-form-item) {
  margin-bottom: 23px;
}

.login__form :deep(.el-form-item__label) {
  padding-bottom: 9px;
  color: #34435e;
  font-size: 13px;
  font-weight: 700;
}

.login__form :deep(.el-input__wrapper) {
  min-height: 54px;
  padding: 0 15px;
  border: 1px solid #e2e7f0;
  border-radius: 12px;
  background: rgba(255,255,255,.88);
  box-shadow: 0 2px 7px rgba(30,50,90,.025);
  transition: all .25s ease;
}

.login__form :deep(.el-input__wrapper:hover) {
  border-color: #a4b4d8;
  box-shadow: 0 4px 14px rgba(68,95,150,.07);
}

.login__form :deep(.el-input__wrapper.is-focus) {
  border-color: #627dbd;
  box-shadow: 0 0 0 4px rgba(85,111,174,.11);
}

.login__form :deep(.el-input__inner) {
  color: #283b5d;
  font-size: 13px;
}

.login__form :deep(.el-input__inner::placeholder) {
  color: #aab3c2;
}

.login__form :deep(.el-input__prefix-inner > .el-icon) {
  color: #8192b0;
  font-size: 17px;
}

/* ================= SUBMIT BUTTON ================= */

.login__submit {
  position: relative;
  display: flex;
  align-items: center;
  justify-content: center;
  width: 100%;
  height: 55px;
  margin-top: 9px;
  overflow: hidden;
  border: none;
  border-radius: 12px;
  background: linear-gradient(110deg, #344b80 0%, #536db0 55%, #435c99 100%);
  box-shadow: 0 8px 20px rgba(55,79,135,.23);
  color: white;
  font-size: 14px;
  font-weight: 700;
  letter-spacing: .2px;
  transition: transform .25s, box-shadow .25s, background .25s;
}

.login__submit:hover:not(:disabled) {
  transform: translateY(-2px);
  background: linear-gradient(110deg, #425d9b, #637fbe);
  box-shadow: 0 12px 25px rgba(55,79,135,.3);
}

.login__submit:active:not(:disabled) {
  transform: translateY(0);
}

.submit-arrow {
  position: absolute;
  right: 20px;
  font-size: 20px;
  transition: transform .25s;
}

.login__submit:hover .submit-arrow {
  transform: translateX(5px);
}

/* ================= ALERT ================= */

.login__alert {
  margin-bottom: 20px;
  border-radius: 10px;
}

/* ================= HELP ================= */

.login__help {
  margin-top: 31px;
  text-align: center;
}

.help-divider {
  display: flex;
  align-items: center;
  gap: 12px;
  margin-bottom: 19px;
}

.help-divider span {
  flex: 1;
  height: 1px;
  background: #e8ebf2;
}

.help-divider i {
  color: #a0aabd;
  font-size: 9px;
  font-style: normal;
  font-weight: 700;
  letter-spacing: 1.4px;
}

.login__help p {
  margin: 0;
  color: #8993a7;
  font-size: 12px;
  line-height: 1.8;
}

.login__help .help-contact {
  color: #526a9e;
  font-weight: 600;
}

/* ================= BOTTOM ================= */

.login__bottom {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 9px;
  margin-top: 32px;
  color: #a2aabd;
  font-size: 9px;
  font-weight: 700;
  letter-spacing: 1.2px;
  text-align: center;
}

.bottom-dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: #56bda6;
}

/* ================= RESPONSIVE ================= */

@media (max-width: 900px) {
  .login {
    max-width: 440px;
    padding: 38px 32px;
  }
}

@media (max-width: 480px) {
  .login {
    padding: 30px 23px;
    border-radius: 19px;
  }

  .login__welcome h1 {
    font-size: 31px;
  }

  .login__security {
    font-size: 10px;
  }

  .login__bottom {
    font-size: 8px;
    letter-spacing: .7px;
  }
}

@media (prefers-reduced-motion: reduce) {
  .login {
    animation: none;
  }

  .login__submit,
  .submit-arrow {
    transition: none;
  }
}
</style>
