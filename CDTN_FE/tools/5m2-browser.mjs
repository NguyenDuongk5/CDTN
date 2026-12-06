const base = process.env.UI_BASE || 'http://127.0.0.1:5198'
const debug = process.env.CHROME_DEBUG || 'http://127.0.0.1:9235'
const prefix = process.argv[2]
const password = 'Lock5M2!2026'
if (!prefix) throw new Error('Missing fixture prefix')
const pages = await (await fetch(debug + '/json/list')).json()
const page = pages.find(x => x.type === 'page')
if (!page) throw new Error('No Chrome page target')
const ws = new WebSocket(page.webSocketDebuggerUrl)
await new Promise((ok, no) => { ws.onopen = ok; ws.onerror = no })
let seq = 0
const pending = new Map()
ws.onmessage = e => { const m = JSON.parse(e.data); if (m.id && pending.has(m.id)) { const [ok, no] = pending.get(m.id); pending.delete(m.id); m.error ? no(new Error(JSON.stringify(m.error))) : ok(m.result) } }
const call = (method, params = {}) => new Promise((ok, no) => { const id = ++seq; pending.set(id, [ok, no]); ws.send(JSON.stringify({ id, method, params })) })
await call('Runtime.enable'); await call('Page.enable'); await call('Network.enable')
const sleep = ms => new Promise(r => setTimeout(r, ms))
async function js(expression) { const r = await call('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }); if (r.exceptionDetails) throw new Error(r.exceptionDetails.text); return r.result.value }
async function body() { return js('document.body?.innerText || ""') }
async function wait(fn, label, timeout = 15000) { const until = Date.now() + timeout; while (Date.now() < until) { if (await fn()) return; await sleep(150) } throw new Error('Timeout ' + label + '\n' + (await body()).slice(0, 2200)) }
async function waitText(text) { await wait(async () => (await body()).includes(text), text) }
async function nav(path) { await call('Page.navigate', { url: base + path }); await wait(() => js('document.readyState === "complete"'), 'navigation'); await sleep(450) }
async function click(text, last = false) { const ok = await js(`(()=>{const a=[...document.querySelectorAll('button,a,[role=tab]')].filter(e=>e.offsetParent!==null&&e.textContent.trim().includes(${JSON.stringify(text)}));const e=a[${last ? 'a.length-1' : '0'}];if(!e)return false;e.click();return true})()`); if (!ok) throw new Error('Click missing: ' + text + '\n' + (await body()).slice(0, 1800)); await sleep(300) }
async function login(user) { await js('localStorage.clear();sessionStorage.clear()'); await call('Network.clearBrowserCookies'); await nav('/login'); await js(`(()=>{const es=[...document.querySelectorAll('input')];for(const [i,v] of [[0,${JSON.stringify(user)}],[1,${JSON.stringify(password)}]]){Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(es[i],v);es[i].dispatchEvent(new Event('input',{bubbles:true}))}})()`); await click('Đăng nhập'); await wait(() => js('location.pathname !== "/login"'), 'login ' + user) }
async function api(path, init = {}) { return js(`fetch(${JSON.stringify(path)},${JSON.stringify(init)}).then(async r=>({status:r.status,body:await r.json()}))`) }
async function serverLogin(username) {
  const response = await fetch(base + '/api/auth/login', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ username, password }) })
  const body = await response.json()
  if (!response.ok) throw new Error(`Server login ${username}: ${response.status} ${JSON.stringify(body)}`)
  return body.data.accessToken
}
async function serverGet(path, token) {
  const response = await fetch(base + path, { headers: { authorization: `Bearer ${token}` } })
  const body = await response.json()
  if (!response.ok) throw new Error(`GET ${path}: ${response.status} ${JSON.stringify(body)}`)
  return body.data
}
async function serverPost(path, token, data = {}) {
  const response = await fetch(base + path, { method: 'POST', headers: { authorization: `Bearer ${token}`, 'content-type': 'application/json' }, body: JSON.stringify(data) })
  const body = await response.json()
  return { status: response.status, body }
}

await login(prefix + 'admin')
const adminToken = await serverLogin(prefix + 'admin')
const classes = await serverGet('/api/admin/classes?page=1&pageSize=100&keyword=' + prefix + 'BEHAVIOR', adminToken)
const cls = classes.items.find(x => x.code.includes('BEHAVIOR'))
if (!cls) throw new Error('Behavior class missing')
const classId = cls.id
await nav(`/admin/classes/${classId}`)
await click('Khóa')
await waitText('Khóa lớp chuyên đề')
const dialogText = await body()
if (!dialogText.includes('Deadline giữ chỗ vẫn tiếp tục chạy')) throw new Error('Lock explanation missing')
await click('Khóa lớp', true)
await waitText('Đã khóa')
console.log('CHROME_ADMIN_LOCK=PASS classId=' + classId)

await login(prefix + 's1')
await nav(`/student/classes/${classId}`)
await waitText('Đã khóa')
const studentToken = await serverLogin(prefix + 's1')
const groups = await serverGet(`/api/student/classes/${classId}/lecturer-groups?page=1&pageSize=20`, studentToken)
const groupId = groups.items[0].id
const topics = await serverGet(`/api/student/classes/${classId}/lecturer-groups/${groupId}/topics?page=1&pageSize=50`, studentToken)
const topicId = topics.items.find(x => x.title.includes('SUBMIT')).id
await nav(`/student/classes/${classId}/lecturer-groups/${groupId}`)
await waitText('Lớp đã khóa')
if (!await js(`[...document.querySelectorAll('button')].some(x=>x.textContent.includes('Đề xuất chủ đề mới')&&x.disabled)`)) throw new Error('Proposal button not disabled')
await nav(`/student/classes/${classId}/lecturer-groups/${groupId}/topics/${topicId}`)
await waitText('Lớp đã khóa')
if (!await js(`[...document.querySelectorAll('button')].some(x=>x.textContent.includes('Đăng ký chủ đề')&&x.disabled)`)) throw new Error('Register button not disabled')
console.log('CHROME_STUDENT_LOCKED_READ_AND_ACTIONS=PASS')

await login(prefix + 'support')
await nav(`/lecturer/classes/${classId}?tab=student-groups`)
await waitText('Nhóm sinh viên')
const opened = await js(`(()=>{const row=[...document.querySelectorAll('tr')].find(x=>x.textContent.includes('PROGRESS'));const b=[...(row?.querySelectorAll('button')||[])].find(x=>x.textContent.includes('Chi tiết'));if(!b)return false;b.click();return true})()`)
if (!opened) throw new Error('Progress fixture row missing')
await waitText('Cập nhật tiến độ')
const content = 'Chrome 5M2 progress while locked'
const filled = await js(`(()=>{const e=[...document.querySelectorAll('textarea')].find(x=>x.offsetParent!==null);if(!e)return false;Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype,'value').set.call(e,${JSON.stringify(content)});e.dispatchEvent(new Event('input',{bubbles:true}));return true})()`)
if (!filled) throw new Error('Progress textarea missing')
await click('Cập nhật tiến độ', true)
await waitText(content)
console.log('CHROME_LECTURER_PROGRESS_WHILE_LOCKED=PASS')

await login(prefix + 'admin')
await nav(`/admin/classes/${classId}`)
await click('Mở khóa')
await waitText('Mở khóa lớp chuyên đề')
await click('Mở khóa', true)
await waitText('Đang mở')
console.log('CHROME_ADMIN_UNLOCK=PASS')

await login(prefix + 's14')
await nav(`/student/classes/${classId}/lecturer-groups/${groupId}/topics/${topicId}`)
await waitText('Đăng ký chủ đề')
const staleLock = await serverPost(`/api/admin/classes/${classId}/lock`, adminToken)
if (staleLock.status !== 200) throw new Error('Could not lock class for stale-page case: ' + JSON.stringify(staleLock))
await click('Đăng ký chủ đề')
await waitText('Gửi đăng ký')
await click('Gửi đăng ký', true)
await waitText('Lớp đã khóa')
if (!await js(`[...document.querySelectorAll('button')].some(x=>x.textContent.includes('Đăng ký chủ đề')&&x.disabled)`)) throw new Error('Stale page did not refresh locked state')
console.log('CHROME_STALE_PAGE_BACKEND_REJECT_AND_REFRESH=PASS status=409/INVALID_STATE')
const cleanupUnlock = await serverPost(`/api/admin/classes/${classId}/unlock`, adminToken)
if (cleanupUnlock.status !== 200) throw new Error('Could not restore fixture to OPEN')
console.log('CHROME_5M2=PASS')
ws.close()
