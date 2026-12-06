import { apiClient, authClient, refreshSession, unwrap } from './http'
import type {
  ApiMessageResponse,
  ApiResponse,
  AuthResponse,
  ChangePasswordPayload,
  LoginPayload,
  UpdateProfilePayload,
  UserInfo,
} from './types'

/** API xác thực, khớp CDTN.API/Controllers/AuthController.cs (route gốc: /api/auth). */
export const authApi = {
  /** POST /api/auth/login: trả access token + người dùng; Backend đặt cookie refresh token. */
  async login(payload: LoginPayload): Promise<AuthResponse> {
    const res = await authClient.post<ApiResponse<AuthResponse>>('/auth/login', payload)
    return unwrap(res.data)
  },

  /** POST /api/auth/refresh (cookie + X-Requested-With). Dùng chung một promise. */
  refresh: refreshSession,

  /** POST /api/auth/logout: thu hồi refresh token và xóa cookie. */
  async logout(): Promise<void> {
    await authClient.post<ApiMessageResponse>('/auth/logout')
  },

  /** GET /api/auth/me */
  async me(): Promise<UserInfo> {
    const res = await apiClient.get<ApiResponse<UserInfo>>('/auth/me')
    return unwrap(res.data)
  },

  /** PUT /api/auth/me: chỉ cập nhật các trường hồ sơ người dùng được phép tự sửa. */
  async updateProfile(payload: UpdateProfilePayload): Promise<{ user: UserInfo; message: string | null }> {
    const res = await apiClient.put<ApiResponse<UserInfo>>('/auth/me', payload)
    return { user: unwrap(res.data), message: res.data.message }
  },

  /** PUT /api/auth/change-password: Backend thu hồi các phiên khác và cấp phiên mới cho thiết bị này. */
  async changePassword(payload: ChangePasswordPayload): Promise<{ session: AuthResponse; message: string | null }> {
    const res = await apiClient.put<ApiResponse<AuthResponse>>('/auth/change-password', payload)
    return { session: unwrap(res.data), message: res.data.message }
  },
}
