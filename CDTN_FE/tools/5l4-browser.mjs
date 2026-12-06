import { execFileSync } from 'node:child_process'

const base = 'http://localhost:5197'
const debug = 'http://127.0.0.1:9231'
const f = {
  prefix: 'ui5l420261120074602149', password: 'Progress5L4!2026',
  main: 'ui5l420261120074602149main', supervisor: 'ui5l420261120074602149supervisor',
  support: 'ui5l420261120074602149support', student: 'ui5l420261120074602149student',
  flowClassId: 234, flowGroupId: 211, flowAssignmentId: 200,
  raceClassId: 235, raceGroupId: 212, raceAssignmentId: 201,
}
const pages = await (await fetch(debug + '/json/list')).json()
const page = pages.find(x => x.type === 'page' && x.url.startsWith(base)) ?? pages.find(x => x.type === 'page')
if (!page) throw new Error('No Chrome page target')
const ws = new WebSocket(page.webSocketDebuggerUrl)
await new Promise((ok, no) => { ws.onopen = ok; ws.onerror = no })
let id = 0
const pending = new Map()
const requests = []
ws.onmessage = async e => {
  const m = JSON.parse(e.data)
  if (m.method === 'Network.requestWillBeSent' && m.params.request.url.includes('/progress'))
    requests.push({ requestId: m.params.requestId, url: m.params.request.url, method: m.params.request.method, postData: m.params.request.postData })
  if (m.method === 'Network.responseReceived') {
    const item = requests.find(x => x.requestId === m.params.requestId)
    if (item) item.status = m.params.response.status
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
async function js(expression) { const r = await call('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }); if (r.exceptionDetails) throw new Error(r.exceptionDetails.text); return r.result.value }
async function body() { return js('document.body?.innerText || ""') }
async function wait(fn, label, timeout = 15000) { const until = Date.now() + timeout; while (Date.now() < until) { if (await fn()) return; await sleep(150) } throw new Error('Timeout ' + label + '\n' + (await body()).slice(0, 2200)) }
async function waitText(value) { await wait(async () => (await body()).includes(value), value) }
async function nav(path) { await call('Page.navigate', { url: base + path }); await wait(() => js('document.readyState === "complete"'), 'navigation'); await sleep(500) }
async function click(value, last = false) {
  const ok = await js(`(()=>{const a=[...document.querySelectorAll('button,a,[role=tab]')].filter(e=>e.offsetParent!==null&&e.textContent.trim().includes(${JSON.stringify(value)}));const e=a[${last ? 'a.length-1' : '0'}];if(!e)return false;e.click();return true})()`)
  if (!ok) throw new Error('Clickable not found: ' + value + '\n' + (await body()).slice(0, 1800)); await sleep(300)
}
async function input(selector, value) {
  const ok = await js(`(()=>{const e=[...document.querySelectorAll(${JSON.stringify(selector)})].filter(x=>x.offsetParent!==null).at(-1);if(!e)return false;const p=e instanceof HTMLTextAreaElement?HTMLTextAreaElement.prototype:HTMLInputElement.prototype;Object.getOwnPropertyDescriptor(p,'value').set.call(e,${JSON.stringify(value)});e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}));return true})()`)
  if (!ok) throw new Error('Input not found: ' + selector)
}
async function login(username) {
  await js('localStorage.clear();sessionStorage.clear()'); await call('Network.clearBrowserCookies'); await nav('/login')
  const inputs = await js('document.querySelectorAll("input").length'); if (inputs < 2) throw new Error('Login inputs missing')
  await js(`(()=>{const es=[...document.querySelectorAll('input')];for(const [i,v] of [[0,${JSON.stringify(username)}],[1,${JSON.stringify(f.password)}]]){Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(es[i],v);es[i].dispatchEvent(new Event('input',{bubbles:true}))}})()`)
  await click('Đăng nhập'); await wait(() => js('location.pathname !== "/login"'), 'login ' + username)
}
async function openGroup(username, classId) {
  await login(username); await nav(`/lecturer/classes/${classId}?tab=student-groups`)
  await waitText('Nhóm sinh viên & tiến độ')
  await wait(() => js(`[...document.querySelectorAll('button')].some(e=>e.offsetParent!==null&&e.textContent.trim()==='Chi tiết')`), 'student group detail button')
  const opened = await js(`(()=>{const e=[...document.querySelectorAll('button')].find(x=>x.offsetParent!==null&&x.textContent.trim()==='Chi tiết');if(!e)return false;e.click();return true})()`)
  if (!opened) throw new Error('Could not open group detail')
  await waitText('Chủ đề hiện tại')
}
async function openActionSelect() {
  const ok = await js(`(()=>{const labels=[...document.querySelectorAll('.el-form-item')];const item=labels.find(x=>x.textContent.includes('Thao tác'));const e=item?.querySelector('.el-select__wrapper');if(!e)return false;e.click();return true})()`)
  if (!ok) throw new Error('Action select missing\n' + (await body()).slice(0, 2200)); await sleep(250)
}
async function selectAction(label) {
  await openActionSelect()
  const options = await js(`[...document.querySelectorAll('.el-select-dropdown__item')].filter(x=>x.offsetParent!==null).map(x=>x.textContent.trim())`)
  const ok = await js(`(()=>{const e=[...document.querySelectorAll('.el-select-dropdown__item')].find(x=>x.offsetParent!==null&&x.textContent.trim()===${JSON.stringify(label)});if(!e)return false;e.click();return true})()`)
  if (!ok) throw new Error('Action not available ' + label + ': ' + JSON.stringify(options)); await sleep(200)
  return options
}
async function submitProgress(content, action = null) {
  if (action) await selectAction(action)
  await input('textarea', content)
  const before = requests.length
  await click('Cập nhật tiến độ')
  if (action) { await waitText('Xác nhận chuyển trạng thái'); await click(action === 'Hoàn thành' ? 'Hoàn thành' : 'Xác nhận', true) }
  await wait(() => requests.length > before && requests.at(-1).status, 'progress response')
  await sleep(500)
  return requests.at(-1)
}
function payload(req) { return JSON.parse(req.postData) }

// Support: only notes.
await openGroup(f.support, f.flowClassId)
const supportOptions = await openActionSelect().then(async () => js(`[...document.querySelectorAll('.el-select-dropdown__item')].filter(x=>x.offsetParent!==null).map(x=>x.textContent.trim())`))
await js(`document.body.click()`)
if (JSON.stringify(supportOptions) !== JSON.stringify(['Chỉ cập nhật nội dung'])) throw new Error('Support options: ' + JSON.stringify(supportOptions))
const note = await submitProgress('Support cập nhật nội dung 5L4')
if (note.status !== 201 || payload(note).newStatus !== null) throw new Error('Support payload/status invalid: ' + JSON.stringify(note))
console.log('SUPPORT_NOTE=' + JSON.stringify({ options: supportOptions, status: note.status, payload: payload(note) }))

// Supervisor state transitions.
await openGroup(f.supervisor, f.flowClassId)
const suspend = await submitProgress('GVHD tạm dừng 5L4', 'Tạm dừng')
if (suspend.status !== 201 || payload(suspend).expectedCurrentStatus !== 'IN_PROGRESS' || payload(suspend).newStatus !== 'SUSPENDED') throw new Error('Suspend contract invalid')
const resume = await submitProgress('GVHD tiếp tục 5L4', 'Đang thực hiện')
if (resume.status !== 201 || payload(resume).expectedCurrentStatus !== 'SUSPENDED' || payload(resume).newStatus !== 'IN_PROGRESS') throw new Error('Resume contract invalid')
const completed = await submitProgress('GVHD hoàn thành 5L4', 'Hoàn thành')
if (completed.status !== 201 || payload(completed).expectedCurrentStatus !== 'IN_PROGRESS' || payload(completed).newStatus !== 'COMPLETED') throw new Error('Complete contract invalid')
await waitText('Assignment đã hoàn thành')
if ((await body()).includes('Cập nhật tiến độ')) throw new Error('Completed form still visible')
console.log('FLOW_TRANSITIONS=' + JSON.stringify([suspend, resume, completed].map(x => ({ status: x.status, payload: payload(x) }))))
console.log('COMPLETED_HISTORY_ONLY=PASS')

// Stale form: supervisor opens IN_PROGRESS; main performs first transition using a separate access token.
await openGroup(f.supervisor, f.raceClassId)
await selectAction('Hoàn thành'); await input('textarea', 'Nội dung phiên cũ phải được giữ')
const first = await js(`(async()=>{const login=await fetch('/api/auth/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:${JSON.stringify(f.main)},password:${JSON.stringify(f.password)}})});const lj=await login.json();const token=lj.data.accessToken;const r=await fetch('/api/lecturer/student-groups/${f.raceGroupId}/progress',{method:'POST',headers:{'Content-Type':'application/json','Authorization':'Bearer '+token},body:JSON.stringify({newStatus:'SUSPENDED',expectedCurrentStatus:'IN_PROGRESS',content:'Main wins race 5L4'})});return {status:r.status,body:await r.json()}})()`)
if (first.status !== 201) throw new Error('First race transition failed ' + JSON.stringify(first))
const beforeRace = requests.length; await click('Cập nhật tiến độ'); await waitText('Xác nhận chuyển trạng thái'); await click('Hoàn thành', true)
await wait(() => requests.length > beforeRace && requests.at(-1).status, 'stale response'); await sleep(700)
const stale = requests.at(-1)
if (stale.status !== 409 || payload(stale).expectedCurrentStatus !== 'IN_PROGRESS') throw new Error('Expected stale 409: ' + JSON.stringify(stale))
const staleText = await body(); const textareaValue = await js(`document.querySelector('textarea')?.value`)
if (textareaValue !== 'Nội dung phiên cũ phải được giữ' || !staleText.includes('Tạm dừng')) throw new Error('Stale form was not preserved/refreshed')
console.log('STALE_CONFLICT=' + JSON.stringify({ first, stale: { status: stale.status, payload: payload(stale) }, contentPreserved: textareaValue, refreshed: 'SUSPENDED' }))

// Close class after progress, then student can still read history and notifications.
const harness = (...args) => execFileSync('dotnet', ['run', '--project', 'tools/ProgressWorkflowBrowserHarness/ProgressWorkflowBrowserHarness.csproj', '--no-build', '--', ...args], { cwd: process.cwd(), encoding: 'utf8' })
console.log(harness('close', f.prefix).trim())
await login(f.student); await nav(`/student/classes/${f.flowClassId}/my-group`); await waitText('Lịch sử tiến độ'); await waitText('Support cập nhật nội dung 5L4'); await waitText('GVHD hoàn thành 5L4')
const historyText = await body(); for (const value of ['Support cập nhật nội dung 5L4', 'GVHD tạm dừng 5L4', 'GVHD tiếp tục 5L4', 'GVHD hoàn thành 5L4']) if (!historyText.includes(value)) throw new Error('Missing history ' + value)
if ((historyText.match(/GVHD|Support/g) ?? []).length < 4) throw new Error('Progress creator names missing')
await nav('/notifications'); await waitText('Cập nhật tiến độ'); await waitText('Assignment đã hoàn thành')
console.log('STUDENT_CLOSED_CLASS_HISTORY_AND_NOTIFICATIONS=PASS')
console.log('NETWORK_PROGRESS=' + JSON.stringify(requests.map(x => ({ status: x.status, payload: x.postData ? JSON.parse(x.postData) : null }))))
console.log('BROWSER_5L4=PASS')
ws.close()
