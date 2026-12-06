import { createApp } from 'vue'
import { createPinia } from 'pinia'
import ElementPlus, { ElMessage } from 'element-plus'
import vi from 'element-plus/es/locale/lang/vi'
import 'element-plus/dist/index.css'
import './styles/main.css'

import App from './App.vue'
import router from './router'
import { setAuthHandlers } from './api/http'
import { useAuthStore } from './stores/auth'

const app = createApp(App)
const pinia = createPinia()

app.use(pinia)
app.use(ElementPlus, { locale: vi })

// Nối lớp HTTP với store và router (đặt ở đây để tránh import vòng giữa các module).
const auth = useAuthStore(pinia)
setAuthHandlers({
  onSessionRefreshed: (session) => auth.applySession(session),

  onSessionExpired: (error) => {
    if (!auth.isAuthenticated) return
    auth.clearSession()
    ElMessage.warning({ message: error.message, grouping: true })
    const current = router.currentRoute.value
    const keep = !current.meta.public && current.name !== 'login'
    void router.replace({ name: 'login', query: keep ? { redirect: current.fullPath } : {} })
  },

  onPasswordChangeRequired: () => {
    auth.markPasswordChangeRequired()
    ElMessage.warning({ message: 'Bạn cần đổi mật khẩu trước khi sử dụng hệ thống.', grouping: true })
    void router.replace({ name: 'change-password' })
  },
})

app.use(router)

// Chờ khôi phục phiên + điều hướng đầu tiên xong mới hiển thị, tránh nháy trang đăng nhập khi tải lại.
void router.isReady().then(() => app.mount('#app'))
