import fs from 'node:fs/promises'
import path from 'node:path'
import WebSocket from 'ws'

const port = Number(process.env.CHROME_DEBUG_PORT ?? 9234)
const appUrl = process.env.APP_URL ?? 'http://localhost:5194'
const fixture = process.env.FIXTURE_CODE ?? ''
const output = path.resolve('artifacts/notifications-5j2')
const [page] = (await fetch(`http://127.0.0.1:${port}/json`).then((response) => response.json())).filter((item) => item.type === 'page')
if (!page) throw new Error('Chrome page not found.')
const ws = new WebSocket(page.webSocketDebuggerUrl)
await new Promise((resolve, reject) => { ws.once('open', resolve); ws.once('error', reject) })
let id = 0
const pending = new Map()
ws.on('message', (raw) => {
  const message = JSON.parse(raw.toString())
  const task = pending.get(message.id)
  if (!task) return
  pending.delete(message.id)
  message.error ? task.reject(new Error(message.error.message)) : task.resolve(message.result)
})
const command = (method, params = {}) => new Promise((resolve, reject) => {
  const requestId = ++id
  pending.set(requestId, { resolve, reject })
  ws.send(JSON.stringify({ id: requestId, method, params }))
})
const wait = (ms) => new Promise((resolve) => setTimeout(resolve, ms))
async function evaluate(expression) {
  const result = await command('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true })
  if (result.exceptionDetails) throw new Error(result.exceptionDetails.exception?.description ?? result.exceptionDetails.text)
  return result.result.value
}
async function navigate(route) { await command('Page.navigate', { url: `${appUrl}${route}` }); await wait(1200) }
async function capture(name) {
  const result = await command('Page.captureScreenshot', { format: 'png', captureBeyondViewport: false })
  await fs.mkdir(output, { recursive: true })
  await fs.writeFile(path.join(output, `${name}.png`), Buffer.from(result.data, 'base64'))
}
async function login(username) {
  await navigate('/login')
  await evaluate(`(() => {
    const inputs = document.querySelectorAll('input')
    const set = (input, value) => {
      Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, value)
      input.dispatchEvent(new Event('input', { bubbles: true }))
    }
    set(inputs[0], ${JSON.stringify(username)})
    set(inputs[1], 'Demo@2026')
    document.querySelector('button[type="submit"]').click()
  })()`)
  await wait(1700)
  if ((await evaluate('location.pathname')) === '/login') throw new Error(`Login failed: ${username}`)
}
async function resetSession() {
  await command('Network.clearBrowserCookies')
  await navigate('/login')
  await evaluate('localStorage.clear(); sessionStorage.clear()')
}

await command('Page.enable')
await command('Runtime.enable')
await command('Network.enable')
await command('Emulation.setDeviceMetricsOverride', { width: 1440, height: 960, deviceScaleFactor: 1, mobile: false })

await resetSession()
await login('demo_sv01')
const badgeBefore = Number(await evaluate("document.querySelector('.notification-badge .el-badge__content')?.textContent ?? '0'"))
await navigate('/notifications')
const ownerText = await evaluate('document.body.innerText')
if (!ownerText.includes(fixture) || !ownerText.includes('TOPIC_RESERVATION_EXPIRING')) throw new Error('Owner fixture is not visible.')
await capture('01-owner-list-unread')
await evaluate(`(() => {
  const item = [...document.querySelectorAll('.notification-item')].find((node) => node.innerText.includes(${JSON.stringify(fixture)}) && node.innerText.includes('Chưa đọc'))
  const button = [...item.querySelectorAll('button')].find((node) => node.innerText.includes('Đánh dấu đã đọc'))
  button.click()
})()`)
await wait(1400)
const badgeAfter = Number(await evaluate("document.querySelector('.notification-badge .el-badge__content')?.textContent ?? '0'"))
if (badgeAfter !== badgeBefore - 1) throw new Error(`Badge did not decrease once: ${badgeBefore} -> ${badgeAfter}`)
await capture('02-owner-after-mark-read')
await evaluate(`([...document.querySelectorAll('.el-segmented__item')].find((node) => node.innerText.includes('Đã đọc'))).click()`)
await wait(900)
if (!(await evaluate('document.body.innerText')).includes('Đã đọc')) throw new Error('Read filter did not render.')
await capture('03-owner-read-filter')

await navigate('/notifications')
await evaluate(`(() => {
  const item = [...document.querySelectorAll('.notification-item')].find((node) => node.innerText.includes(${JSON.stringify(fixture)}) && node.innerText.includes('Mở nội dung liên quan'))
  ;[...item.querySelectorAll('button')].find((node) => node.innerText.includes('Mở nội dung liên quan')).click()
})()`)
await wait(900)
if ((await evaluate('location.pathname')) !== '/student/classes') throw new Error('Internal notification link did not navigate through router.')

await resetSession()
await login('demo_sv08')
await navigate('/notifications')
const otherText = await evaluate('document.body.innerText')
const fixtureOccurrences = otherText.split(fixture).length - 1
if (fixtureOccurrences !== 1) throw new Error(`Other account fixture count invalid: ${fixtureOccurrences}`)
await capture('04-other-account-isolated')
console.log(`OWNER_BADGE=${badgeBefore}->${badgeAfter}`)
console.log(`OWNER_FIXTURE_VISIBLE=true;INTERNAL_LINK=/student/classes`)
console.log(`OTHER_ACCOUNT_FIXTURE_OCCURRENCES=${fixtureOccurrences}`)
console.log('NOTIFICATION_UI_5J2=PASS')
ws.close()
