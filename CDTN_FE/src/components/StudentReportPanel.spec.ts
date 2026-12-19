import { flushPromises, mount } from '@vue/test-utils'
import ElementPlus from 'element-plus'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { studentApi } from '@/api/student'
import StudentReportPanel from './StudentReportPanel.vue'
import type { ReportDto } from '@/api/types'

const report: ReportDto = {
  id: 1,
  classId: 3,
  studentGroupId: 10,
  latestVersion: {
    id: 2,
    version: 2,
    uploaderId: 7,
    uploadedAt: '2026-01-02T00:00:00Z',
    originalFileName: 'v2.pdf',
    fileSize: 8,
    contentType: 'application/pdf',
    sha256: 'hash2',
    reviews: [{ id: 2, reportVersionId: 2, reviewerId: 20, reviewerName: 'GV', result: 'PASS', comment: '??t', reviewedAt: '2026-01-02T00:00:00Z' }],
  },
  versions: [
    {
      id: 2, version: 2, uploaderId: 7, uploadedAt: '2026-01-02T00:00:00Z', originalFileName: 'v2.pdf',
      fileSize: 8, contentType: 'application/pdf', sha256: 'hash2',
      reviews: [{ id: 2, reportVersionId: 2, reviewerId: 20, reviewerName: 'GV', result: 'PASS', comment: '??t', reviewedAt: '2026-01-02T00:00:00Z' }],
    },
    {
      id: 1, version: 1, uploaderId: 7, uploadedAt: '2026-01-01T00:00:00Z', originalFileName: 'v1.pdf',
      fileSize: 8, contentType: 'application/pdf', sha256: 'hash1', reviews: [],
    },
  ],
}

afterEach(() => vi.restoreAllMocks())

describe('StudentReportPanel version upload policy', () => {
  it('keeps upload enabled for the leader after the latest version passes and shows history', async () => {
    vi.spyOn(studentApi, 'getReport').mockResolvedValue(report)
    const wrapper = mount(StudentReportPanel, {
      props: { classId: 3, groupId: 10, isLeader: true },
      global: { plugins: [ElementPlus] },
    })
    await flushPromises()

    expect(wrapper.find('.el-upload').exists()).toBe(true)
    expect(wrapper.text()).toContain('v1.pdf')
    expect(wrapper.text()).toContain('v2.pdf')
  })

  it('does not expose upload to a regular member', async () => {
    vi.spyOn(studentApi, 'getReport').mockResolvedValue(report)
    const wrapper = mount(StudentReportPanel, {
      props: { classId: 3, groupId: 10, isLeader: false },
      global: { plugins: [ElementPlus] },
    })
    await flushPromises()

    expect(wrapper.find('.el-upload').exists()).toBe(false)
  })
})
