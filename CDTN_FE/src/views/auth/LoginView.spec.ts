import { flushPromises, mount } from '@vue/test-utils'
import ElementPlus from 'element-plus'
import { reactive } from 'vue'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/api/errors'
import LoginView from './LoginView.vue'

const login = vi.fn()
const snapshot = vi.fn(() => ({ isAuthenticated: true, role: 'STUDENT', mustChangePassword: false }))
const replace = vi.fn()

vi.mock('@/stores/auth', () => ({
  useAuthStore: () => ({
    bootError: null,
    login,
    snapshot,
  }),
}))

vi.mock('vue-router', () => ({
  useRoute: () => reactive({ query: {} }),
  useRouter: () => ({ replace, resolve: (path: string) => ({ fullPath: path }) }),
}))

function render() {
  return mount(LoginView, {
    global: { plugins: [ElementPlus] },
  })
}

beforeEach(() => {
  login.mockReset()
  replace.mockReset()
  snapshot.mockClear()
})

afterEach(() => vi.restoreAllMocks())

describe('LoginView', () => {
  it('AUTH-FE-001 submits trimmed username and navigates after successful login', async () => {
    login.mockResolvedValue({ id: 1, username: 'student', role: 'STUDENT' })
    const wrapper = render()

    const inputs = wrapper.findAll('input')
    await inputs[0]!.setValue('  student  ')
    await inputs[1]!.setValue('secret')
    await wrapper.find('form').trigger('submit')
    await flushPromises()

    expect(login).toHaveBeenCalledWith({ username: 'student', password: 'secret' })
    expect(replace).toHaveBeenCalledWith('/student/dashboard')
  })

  it('AUTH-FE-002 does not call login when required fields are empty', async () => {
    const wrapper = render()

    const inputs = wrapper.findAll('input')
    await inputs[0]!.trigger('blur')
    await inputs[1]!.trigger('blur')
    await wrapper.find('form').trigger('submit')
    await flushPromises()

    expect(login).not.toHaveBeenCalled()
    expect(replace).not.toHaveBeenCalled()
  })

  it('AUTH-FE-003 displays the backend authentication error and clears the password', async () => {
    login.mockRejectedValue(new ApiError(401, 'INVALID_CREDENTIALS', 'Sai tài kho?n ho?c m?t kh?u.'))
    const wrapper = render()

    const inputs = wrapper.findAll('input')
    await inputs[0]!.setValue('student')
    await inputs[1]!.setValue('wrong')
    await wrapper.find('form').trigger('submit')
    await flushPromises()

    expect(wrapper.text()).toContain('Sai tài kho?n ho?c m?t kh?u.')
    expect((inputs[1]!.element as HTMLInputElement).value).toBe('')
    expect(replace).not.toHaveBeenCalled()
  })
})
