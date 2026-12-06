import fs from 'node:fs/promises'
import path from 'node:path'
import WebSocket from 'ws'

const debugPort = Number(process.env.CHROME_DEBUG_PORT ?? 9233)
const appUrl = process.env.APP_URL ?? 'http://127.0.0.1:5193'
const outputDir = path.resolve(process.env.OUTPUT_DIR ?? 'artifacts/theme-preview')
const username = process.env.DEMO_USERNAME ?? 'demo_sv01'
const password = process.env.DEMO_PASSWORD ?? 'Demo@2026'
const role = process.env.DEMO_ROLE ?? 'student'

const pages = await fetch(`http://127.0.0.1:${debugPort}/json`).then((response) => response.json())
const page = pages.find((item) => item.type === 'page')
if (!page) throw new Error('Không tìm thấy Chrome page qua DevTools Protocol.')

const ws = new WebSocket(page.webSocketDebuggerUrl)
await new Promise((resolve, reject) => {
  ws.once('open', resolve)
  ws.once('error', reject)
})

let nextId = 1
const pending = new Map()
ws.on('message', (raw) => {
  const message = JSON.parse(raw.toString())
  if (!message.id || !pending.has(message.id)) return
  const { resolve, reject } = pending.get(message.id)
  pending.delete(message.id)
  if (message.error) reject(new Error(message.error.message))
  else resolve(message.result)
})

function command(method, params = {}) {
  const id = nextId++
  ws.send(JSON.stringify({ id, method, params }))
  return new Promise((resolve, reject) => pending.set(id, { resolve, reject }))
}

const wait = (milliseconds) => new Promise((resolve) => setTimeout(resolve, milliseconds))

async function navigate(url) {
  await command('Page.navigate', { url })
  await wait(1300)
}

async function evaluate(expression) {
  const result = await command('Runtime.evaluate', {
    expression,
    awaitPromise: true,
    returnByValue: true,
  })
  if (result.exceptionDetails) throw new Error(result.exceptionDetails.text)
  return result.result.value
}

async function capture(name) {
  const result = await command('Page.captureScreenshot', {
    format: 'png',
    captureBeyondViewport: false,
  })
  await fs.mkdir(outputDir, { recursive: true })
  await fs.writeFile(path.join(outputDir, `${name}.png`), Buffer.from(result.data, 'base64'))
}

await command('Page.enable')
await command('Runtime.enable')
await command('Network.enable')
await command('Emulation.setDeviceMetricsOverride', {
  width: 1440,
  height: 960,
  deviceScaleFactor: 1,
  mobile: false,
})

if (process.env.RESET_SESSION === '1') {
  await command('Network.clearBrowserCookies')
  await navigate(`${appUrl}/login`)
  await evaluate('localStorage.clear(); sessionStorage.clear()')
}

if (process.env.REUSE_SESSION !== '1') {
  await navigate(`${appUrl}/login`)
  await capture('01-login')

  await evaluate(`(() => {
    const inputs = document.querySelectorAll('input')
    const setValue = (input, value) => {
      const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set
      setter.call(input, value)
      input.dispatchEvent(new Event('input', { bubbles: true }))
      input.dispatchEvent(new Event('change', { bubbles: true }))
    }
    setValue(inputs[0], ${JSON.stringify(username)})
    setValue(inputs[1], ${JSON.stringify(password)})
    document.querySelector('button[type="submit"]').click()
  })()`)
  await wait(1800)

  const currentUrl = await evaluate('location.href')
  if (currentUrl.includes('/login')) {
    const message = await evaluate("document.body.innerText.slice(0, 500)")
    throw new Error(`Đăng nhập ${username} không thành công: ${message}`)
  }
}

if (role === 'lecturer') {
  await navigate(`${appUrl}/lecturer/classes`)
  await capture('07-lecturer-classes')
  const hasLecturerClass = await evaluate("Boolean(document.querySelector('.el-table__body-wrapper tbody tr'))")
  if (hasLecturerClass) {
    await evaluate("document.querySelector('.el-table__body-wrapper tbody tr').click()")
    await wait(1200)
    await capture('08-lecturer-class-detail')
    const opened = await evaluate(`(() => {
      const button = [...document.querySelectorAll('button')].find((item) => item.innerText.includes('Tạo nhóm giảng viên'))
      button?.click()
      return Boolean(button)
    })()`)
    if (opened) {
      await wait(500)
      await capture('09-lecturer-create-group-dialog')
    }
  }
  ws.close()
  process.exit(0)
}

await navigate(`${appUrl}/student/classes`)
await capture('02-student-classes')

const hasClass = await evaluate("Boolean(document.querySelector('.el-table__body-wrapper tbody tr'))")
if (hasClass) {
  await evaluate("document.querySelector('.el-table__body-wrapper tbody tr').click()")
  await wait(1200)
  await capture('03-student-class-detail')

  const classId = await evaluate("location.pathname.match(/student\\/classes\\/(\\d+)/)?.[1] ?? null")
  if (classId) {
    await navigate(`${appUrl}/student/classes/${classId}/my-group`)
    await capture('05-student-my-group')
    await navigate(`${appUrl}/student/classes/${classId}/requests`)
    await capture('06-student-requests')
  }
}

await navigate(`${appUrl}/student/invitations`)
await capture('04-student-invitations')

ws.close()
