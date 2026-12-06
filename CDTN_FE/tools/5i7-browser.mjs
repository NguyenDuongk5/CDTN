import { execFileSync } from 'node:child_process'

const base = 'http://localhost:5187'
const debug = 'http://127.0.0.1:9227'
const f = {
  prefix: 'ui5i720261113124142737', password: 'Flow5I7!2026',
  main: 'ui5i720261113124142737main', support: 'ui5i720261113124142737support',
  cases: {
    SUCCESS: { classId: 161, groupId: 138, requestId: 208, student: 'ui5i720261113124142737success', assignedAt: '2026-11-13T12:41:42.7371466Z', expiresAt: '2026-11-14T12:41:42.7371466Z' },
    NULL: { classId: 162, groupId: 139, requestId: 209, student: 'ui5i720261113124142737null' },
    EXPIRED: { classId: 163, groupId: 140, requestId: 210, student: 'ui5i720261113124142737expired' },
    WORKER: { classId: 164, groupId: 141, requestId: 211, student: 'ui5i720261113124142737worker' },
  },
}
const mode = process.argv[2] ?? 'permissions-success'
const pages = await (await fetch(debug + '/json/list')).json()
const page = pages.find(x => x.type === 'page' && x.url.startsWith(base)) ?? pages.find(x => x.type === 'page')
if (!page) throw new Error('No Chrome page target')
const ws = new WebSocket(page.webSocketDebuggerUrl)
await new Promise((ok, no) => { ws.onopen = ok; ws.onerror = no })
let id = 0
const pending = new Map()
const network = []
ws.onmessage = e => {
  const m = JSON.parse(e.data)
  if (m.method === 'Network.requestWillBeSent' && m.params.request.url.includes('/reservation/extend')) {
    network.push({ requestId: m.params.requestId, url: m.params.request.url, postData: m.params.request.postData })
  }
  if (m.method === 'Network.responseReceived') {
    const n = network.find(x => x.requestId === m.params.requestId)
    if (n) { n.status = m.params.response.status; n.mimeType = m.params.response.mimeType }
  }
  if (m.id && pending.has(m.id)) {
    const [ok, no] = pending.get(m.id); pending.delete(m.id)
    m.error ? no(new Error(JSON.stringify(m.error))) : ok(m.result)
  }
}
function call(method, params = {}) { return new Promise((ok, no) => { const n = ++id; pending.set(n, [ok, no]); ws.send(JSON.stringify({ id: n, method, params })) }) }
await call('Runtime.enable'); await call('Page.enable'); await call('Network.enable')
await call('Emulation.setTimezoneOverride', { timezoneId: 'Asia/Ho_Chi_Minh' })
const sleep = ms => new Promise(r => setTimeout(r, ms))
async function evalJs(expression) { const r = await call('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }); if (r.exceptionDetails) throw new Error(r.exceptionDetails.text); return r.result.value }
async function text() { return await evalJs('document.body?.innerText || ""') }
async function waitFor(fn, label, timeout = 15000) { const end = Date.now() + timeout; while (Date.now() < end) { if (await fn()) return; await sleep(150) } throw new Error('Timeout: ' + label + '\n' + (await text()).slice(0, 1800)) }
async function waitText(value) { await waitFor(async () => (await text()).includes(value), 'text ' + value) }
async function nav(path) { await call('Page.navigate', { url: base + path }); await waitFor(async () => await evalJs('document.readyState === "complete"'), 'navigation'); await sleep(600) }
async function clickText(value, last = false) {
  const ok = await evalJs(`(()=>{const es=[...document.querySelectorAll('button,a,[role=tab]')].filter(e=>e.offsetParent!==null&&e.textContent.trim().includes(${JSON.stringify(value)}));const e=es[${last ? 'es.length-1' : '0'}];if(!e)return false;e.click();return true})()`)
  if (!ok) throw new Error('Clickable not found: ' + value + '\n' + (await text()).slice(0, 1800)); await sleep(350)
}
async function clickFirstDetail() { await clickText('Chi tiết'); await waitText('Hạn giữ chỗ') }
async function setVisibleInput(index, value, selector = 'input') {
  const ok = await evalJs(`(()=>{const es=[...document.querySelectorAll(${JSON.stringify(selector)})].filter(e=>e.offsetParent!==null);const e=${index < 0 ? `es.at(${index})` : `es[${index}]`};if(!e)return false;const p=e instanceof HTMLTextAreaElement?HTMLTextAreaElement.prototype:HTMLInputElement.prototype;Object.getOwnPropertyDescriptor(p,'value').set.call(e,${JSON.stringify(value)});e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}));e.blur();return true})()`)
  if (!ok) throw new Error('Visible input not found ' + selector + '[' + index + ']')
}
async function login(user) {
  await evalJs('localStorage.clear();sessionStorage.clear()'); await call('Network.clearBrowserCookies'); await nav('/login')
  await setVisibleInput(0, user); await setVisibleInput(1, f.password); await clickText('Đăng nhập')
  await waitFor(async () => !(await evalJs('location.pathname')).includes('/login'), 'login ' + user)
}
async function openGroup(user, item) {
  await login(user); await nav(`/lecturer/classes/${item.classId}?tab=student-groups`); await waitText('Nhóm sinh viên & tiến độ'); await waitFor(async () => (await text()).includes('Chi tiết'), 'student group row'); await clickFirstDetail()
}
function harness(...args) {
  return execFileSync('dotnet', ['.tmp\\5i7-artifacts\\bin\\ReservationDeadlineBrowserHarness\\debug\\ReservationDeadlineBrowserHarness.dll', ...args], { cwd: process.cwd(), encoding: 'utf8' })
}
async function openExtensionDialog() { await clickText('Gia hạn giữ chỗ'); await waitText('Hạn giữ chỗ mới') }
async function fillExtension(date, reason) {
  const local = new Intl.DateTimeFormat('en-GB', { timeZone: 'Asia/Ho_Chi_Minh', day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit', hour12: false }).format(date).replace(',', '')
  const ok = await evalJs(`(()=>{const e=[...document.querySelectorAll('input')].find(x=>x.offsetParent!==null&&x.placeholder==='Chọn ngày giờ mới');if(!e)return false;const s=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set;s.call(e,${JSON.stringify(local)});e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}));e.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',code:'Enter',bubbles:true}));e.blur();return true})()`)
  if (!ok) throw new Error('Extension date input not found')
  await setVisibleInput(-1, reason, 'textarea'); await sleep(300)
  return local
}
async function submitExtension() { await clickText('Gia hạn giữ chỗ', true); await sleep(800) }

if (mode === 'permissions-success') {
  const success = f.cases.SUCCESS
  await openGroup(f.support, success)
  if ((await text()).includes('Gia hạn giữ chỗ')) throw new Error('Support can see extension action')
  console.log('SUPPORT_BUTTON=HIDDEN')
  await openGroup(f.main, f.cases.NULL)
  if ((await text()).includes('Gia hạn giữ chỗ')) throw new Error('NULL deadline can see extension action')
  console.log('NULL_DEADLINE_BUTTON=HIDDEN')
  await openGroup(f.main, success)
  await waitText('Gia hạn giữ chỗ'); console.log('MAIN_ACTIVE_BUTTON=VISIBLE')
  await openExtensionDialog()
  const selected = new Date(new Date(success.expiresAt).getTime() + 48 * 3600_000)
  const local = await fillExtension(selected, 'Gia hạn qua Chrome headless 5I7')
  await submitExtension(); await waitText('Đã gia hạn thời hạn giữ chỗ')
  await waitFor(async () => network.some(x => x.status === 200), 'extend response 200')
  const req = network.at(-1)
  const body = JSON.parse(req.postData)
  const selectedAtPickerPrecision = Math.floor(selected.getTime() / 60_000) * 60_000
  if (Date.parse(body.newExpiresAt) !== selectedAtPickerPrecision) throw new Error(`Timezone mismatch selected=${selected.toISOString()} request=${body.newExpiresAt}`)
  console.log('SUCCESS_SELECTED_LOCAL=' + local)
  console.log('SUCCESS_REQUEST=' + JSON.stringify({ status: req.status, ...body }))
  console.log('SUCCESS_LECTURER_RELOAD=PASS')
  await login(success.student); await nav(`/student/classes/${success.classId}/my-group`); await waitText('Hạn giữ chỗ'); console.log('SUCCESS_STUDENT_MY_GROUP=PASS')
  await nav(`/student/classes/${success.classId}/requests/${success.requestId}`); await waitText('Đã duyệt'); await waitText('Hạn giữ chỗ'); console.log('SUCCESS_STUDENT_REQUEST=PASS')
}

if (mode === 'verify-success-student') {
  const success = f.cases.SUCCESS
  await login(success.student); await nav(`/student/classes/${success.classId}/my-group`); await waitText('Hạn giữ chỗ'); console.log('SUCCESS_STUDENT_MY_GROUP=PASS')
  await nav(`/student/classes/${success.classId}/requests/${success.requestId}`); await waitText('Đã duyệt'); await waitText('Hạn giữ chỗ'); console.log('SUCCESS_STUDENT_REQUEST=PASS')
}

if (mode === 'verify-success-api') {
  const success = f.cases.SUCCESS
  await login(f.main)
  const result = await evalJs(`import('/src/api/lecturer.ts').then(m=>m.lecturerApi.getStudentGroup(${success.groupId}))`)
  console.log('SUCCESS_API_DTO=' + JSON.stringify(result))
}

if (mode === 'stale-expired') {
  const item = f.cases.EXPIRED
  await openGroup(f.main, item); await openExtensionDialog()
  await fillExtension(new Date(Date.now() + 48 * 3600_000), 'Fixture hết hạn khi hộp thoại đang mở')
  console.log(harness('due', String(item.requestId)).trim())
  await submitExtension(); await waitText('Thời hạn giữ chỗ đã hết')
  const req = network.at(-1); console.log('EXPIRED_REQUEST=' + JSON.stringify({ status: req.status, postData: JSON.parse(req.postData) }))
  if (req.status !== 409) throw new Error('Expected 409 expired')
  console.log('EXPIRED_UI=RESERVATION_EXPIRED/RELOADED')
}

if (mode === 'stale-worker') {
  const item = f.cases.WORKER
  await openGroup(f.main, item); await openExtensionDialog()
  await fillExtension(new Date(Date.now() + 48 * 3600_000), 'Fixture worker giải phóng khi hộp thoại đang mở')
  console.log(harness('due', String(item.requestId)).trim())
  console.log(harness('process').trim())
  await submitExtension(); await waitText('Nhóm hoặc assignment đã thay đổi')
  const req = network.at(-1); console.log('WORKER_REQUEST=' + JSON.stringify({ status: req.status, postData: JSON.parse(req.postData) }))
  if (req.status !== 409) throw new Error('Expected 409 invalid state')
  console.log('WORKER_UI=INVALID_STATE/RELOADED')
}

console.log('BROWSER_MODE_' + mode.toUpperCase().replaceAll('-', '_') + '=PASS')
ws.close()
