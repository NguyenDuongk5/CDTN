const base = process.env.UI_BASE || 'http://127.0.0.1:5199'
const debug = process.env.CHROME_DEBUG || 'http://127.0.0.1:9236'
const [student, outsider, classId, groupId, noneId, heldId, runId, pauseId, doneId, reassignedId, currentGroupName] = process.argv.slice(2)
const password = 'Catalog5M3!2026'
if (!currentGroupName) throw new Error('Missing fixture arguments')

const pages = await (await fetch(debug + '/json/list')).json()
const page = pages.find(x => x.type === 'page')
if (!page) throw new Error('No Chrome page target')
const ws = new WebSocket(page.webSocketDebuggerUrl)
await new Promise((ok, no) => { ws.onopen = ok; ws.onerror = no })
let seq = 0
const pending = new Map()
ws.onmessage = event => {
  const message = JSON.parse(event.data)
  if (!message.id || !pending.has(message.id)) return
  const [ok, no] = pending.get(message.id)
  pending.delete(message.id)
  message.error ? no(new Error(JSON.stringify(message.error))) : ok(message.result)
}
const call = (method, params = {}) => new Promise((ok, no) => {
  const id = ++seq
  pending.set(id, [ok, no])
  ws.send(JSON.stringify({ id, method, params }))
})
await call('Runtime.enable')
await call('Page.enable')
await call('Network.enable')
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms))
async function js(expression) {
  const response = await call('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true })
  if (response.exceptionDetails) throw new Error(response.exceptionDetails.text)
  return response.result.value
}
async function body() { return js('document.body?.innerText || ""') }
async function wait(check, label, timeout = 15000) {
  const until = Date.now() + timeout
  while (Date.now() < until) {
    if (await check()) return
    await sleep(150)
  }
  throw new Error(`Timeout ${label}\n${(await body()).slice(0, 2500)}`)
}
async function nav(path) {
  await call('Page.navigate', { url: base + path })
  await wait(() => js('document.readyState === "complete"'), 'navigation')
  await sleep(400)
}
async function login(username) {
  await js('localStorage.clear(); sessionStorage.clear()')
  await call('Network.clearBrowserCookies')
  await nav('/login')
  await js(`(()=>{const fields=[...document.querySelectorAll('input')];for(const [index,value] of [[0,${JSON.stringify(username)}],[1,${JSON.stringify(password)}]]){Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(fields[index],value);fields[index].dispatchEvent(new Event('input',{bubbles:true}))}const button=[...document.querySelectorAll('button')].find(x=>x.textContent.includes('Đăng nhập'));button?.click()})()`)
  await wait(() => js('location.pathname !== "/login"'), `login ${username}`)
}
async function expect(path, texts, absent = []) {
  await nav(path)
  await wait(async () => {
    const content = await body()
    return texts.every(text => content.includes(text))
  }, texts.join(', '))
  const content = await body()
  for (const text of absent) if (content.includes(text)) throw new Error(`Unexpected text ${text}`)
}

await login(student)
await expect(`/student/classes/${classId}`, ['Trưởng nhóm', 'Hỗ trợ'], ['inactive'])
console.log('CHROME_LECTURER_MEMBERS=PASS')
const topic = id => `/student/classes/${classId}/lecturer-groups/${groupId}/topics/${id}`
await expect(topic(noneId), ['Chủ đề chưa được giao cho nhóm sinh viên'])
await expect(topic(heldId), ['Nhóm đang giữ chỗ', 'Chưa bắt đầu'])
await expect(topic(runId), ['Đang thực hiện'])
await expect(topic(pauseId), ['Tạm dừng'])
await expect(topic(doneId), ['Hoàn thành'])
await expect(topic(reassignedId), [currentGroupName, 'Chưa bắt đầu'], [' old'])
console.log('CHROME_ASSIGNMENT_STATES_AND_REASSIGNMENT=PASS')

await login(outsider)
await nav(topic(noneId))
await wait(async () => {
  const content = await body()
  return content.includes('không còn khả dụng') || content.includes('Không tìm thấy') || await js('location.pathname.includes("classes")')
}, 'outsider denied')
const outsiderBody = await body()
if (outsiderBody.includes('Chưa có nhóm thực hiện')) throw new Error('Outsider saw topic detail')
console.log('CHROME_OUTSIDER_DENIED=PASS')
console.log('CHROME_5M3=PASS')
ws.close()
