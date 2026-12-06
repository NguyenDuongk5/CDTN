import { flushPromises, mount } from '@vue/test-utils'
import ElementPlus, { ElMessageBox } from 'element-plus'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { lecturerApi } from '@/api/lecturer'
import { ApiError } from '@/api/errors'
import StudentGroupsTab from './StudentGroupsTab.vue'
import type { LecturerClassDto, ProgressStatus, StudentGroupDetailDto, StudentGroupDto } from '@/api/types'

const row = (overrides: Partial<StudentGroupDto> = {}): StudentGroupDto => ({
  id: 7, classId: 3, name: 'Nhóm 7', status: 'ACTIVE', pendingRequestCount: 0,
  createdAt: '2026-11-01T00:00:00Z', members: [],
  topic: { assignmentId: 9, topicId: 11, topicTitle: 'Chủ đề', lecturerGroupId: 4,
    lecturerGroupName: 'Nhóm GV', progressStatus: 'IN_PROGRESS', assignedAt: '2026-11-01T00:00:00Z',
    reservationExpiresAt: null, isReservationExpired: false },
  canUpdateProgress: true, canAddProgressUpdate: true, allowedProgressTransitions: [], canUnassign: false,
  ...overrides,
})

const detail = (group: StudentGroupDto): StudentGroupDetailDto => ({ group, history: [], progress: [] })
const cls: LecturerClassDto = {
  id: 3, code: 'CDTN', name: 'Lớp', semester: '1', academicYear: '2026', description: null,
  facultyId: 1, facultyCode: 'CNTT', facultyName: 'Công nghệ thông tin', status: 'OPEN',
  mainLecturerName: 'GV chính', isMainLecturer: false, canManageGroups: false,
  registrationStart: null, registrationEnd: null, reservationDurationHours: null,
  minGroupSize: 2, maxGroupSize: 4, allowProposal: true, approvalPolicy: 'GROUP_LEADER',
  studentCount: 2, groupCount: 1, topicCount: 1, myGroups: [],
}

function render() {
  return mount(StudentGroupsTab, { props: { cls, version: 0 }, global: { plugins: [ElementPlus] }, attachTo: document.body })
}

async function open(wrapper: ReturnType<typeof render>) {
  await flushPromises()
  await wrapper.findAll('button').find(button => button.text().includes('Chi tiết'))!.trigger('click')
  await flushPromises()
}

beforeEach(() => {
  vi.spyOn(lecturerApi, 'listStudentGroups').mockResolvedValue({ items: [row()], total: 1, page: 1, pageSize: 10 })
})
afterEach(() => { vi.restoreAllMocks(); document.body.innerHTML = '' })

describe('StudentGroupsTab progress contract', () => {
  it('lets assigned Support add content but exposes no transition not returned by backend', async () => {
    vi.spyOn(lecturerApi, 'getStudentGroup').mockResolvedValue(detail(row({ allowedProgressTransitions: [] })))
    const add = vi.spyOn(lecturerApi, 'addProgress').mockResolvedValue({
      id: 1, status: 'IN_PROGRESS', content: 'Cập nhật', createdByName: 'Support', createdAt: '2026-11-20T00:00:00Z',
    })
    const wrapper = render(); await open(wrapper)
    const progressSelect = wrapper.findAllComponents({ name: 'ElSelect' }).at(-1)!
    expect(progressSelect.findAllComponents({ name: 'ElOption' })).toHaveLength(1)
    const textarea = document.body.querySelector('textarea') as HTMLTextAreaElement
    textarea.value = 'Cập nhật nội dung'
    textarea.dispatchEvent(new Event('input'))
    await wrapper.findAll('button').find(button => button.text().includes('Cập nhật tiến độ'))!.trigger('click')
    await flushPromises()
    expect(add).toHaveBeenCalledWith(7, { newStatus: null, expectedCurrentStatus: undefined, content: 'Cập nhật nội dung' })
  })

  it('sends the status captured when opening for an allowed transition', async () => {
    const group = row({ allowedProgressTransitions: ['SUSPENDED', 'COMPLETED'] })
    vi.spyOn(lecturerApi, 'getStudentGroup').mockResolvedValue(detail(group))
    const add = vi.spyOn(lecturerApi, 'addProgress').mockResolvedValue({
      id: 2, status: 'SUSPENDED', content: 'Tạm dừng', createdByName: 'GVHD', createdAt: '2026-11-20T00:00:00Z',
    })
    vi.spyOn(ElMessageBox, 'confirm').mockImplementation(async () => undefined as never)
    const wrapper = render(); await open(wrapper)
    const selects = wrapper.findAllComponents({ name: 'ElSelect' })
    selects.at(-1)!.vm.$emit('update:modelValue', 'SUSPENDED' satisfies ProgressStatus)
    const textarea = document.body.querySelector('textarea') as HTMLTextAreaElement
    textarea.value = 'Tạm dừng'
    textarea.dispatchEvent(new Event('input'))
    await wrapper.findAll('button').find(button => button.text().includes('Cập nhật tiến độ'))!.trigger('click')
    await flushPromises()
    expect(add).toHaveBeenCalledWith(7, {
      newStatus: 'SUSPENDED', expectedCurrentStatus: 'IN_PROGRESS', content: 'Tạm dừng',
    })
  })

  it('keeps content and refreshes status after a concurrency conflict', async () => {
    const initial = row({ allowedProgressTransitions: ['SUSPENDED', 'COMPLETED'] })
    const refreshed = row({
      topic: { ...initial.topic!, progressStatus: 'SUSPENDED' },
      allowedProgressTransitions: ['IN_PROGRESS'],
    })
    vi.spyOn(lecturerApi, 'getStudentGroup')
      .mockResolvedValueOnce(detail(initial))
      .mockResolvedValueOnce(detail(refreshed))
    vi.spyOn(lecturerApi, 'addProgress').mockRejectedValue(new ApiError(409, 'CONCURRENCY_CONFLICT', 'Conflict'))
    vi.spyOn(ElMessageBox, 'confirm').mockImplementation(async () => undefined as never)
    const wrapper = render(); await open(wrapper)
    wrapper.findAllComponents({ name: 'ElSelect' }).at(-1)!.vm.$emit('update:modelValue', 'COMPLETED')
    const textarea = document.body.querySelector('textarea') as HTMLTextAreaElement
    textarea.value = 'Nội dung cần giữ lại'
    textarea.dispatchEvent(new Event('input'))
    await wrapper.findAll('button').find(button => button.text().includes('Cập nhật tiến độ'))!.trigger('click')
    await flushPromises()
    expect(lecturerApi.getStudentGroup).toHaveBeenCalledTimes(2)
    expect((document.body.querySelector('textarea') as HTMLTextAreaElement).value).toBe('Nội dung cần giữ lại')
    expect(wrapper.text()).toContain('Tạm dừng')
  })

  it('renders a completed assignment as history-only', async () => {
    vi.spyOn(lecturerApi, 'getStudentGroup').mockResolvedValue(detail(row({
      topic: { ...row().topic!, progressStatus: 'COMPLETED' },
      canUpdateProgress: false, canAddProgressUpdate: false, allowedProgressTransitions: [],
    })))
    const wrapper = render(); await open(wrapper)
    expect(wrapper.text()).toContain('Assignment đã hoàn thành')
    expect(wrapper.findAll('button').some(button => button.text().includes('Cập nhật tiến độ'))).toBe(false)
  })
})
