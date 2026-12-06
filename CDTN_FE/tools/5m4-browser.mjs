const base = process.env.UI_BASE || 'http://127.0.0.1:5200'
const debug = process.env.CHROME_DEBUG || 'http://127.0.0.1:9237'
const username = process.argv[2]
const password = 'Profile5M4!2026'
if (!username) throw new Error('Missing fixture username')
const pages = await (await fetch(debug + '/json/list')).json()
const page = pages.find(item => item.type === 'page')
if (!page) throw new Error('No Chrome page target')
const ws = new WebSocket(page.webSocketDebuggerUrl)
await new Promise((ok, no) => { ws.onopen = ok; ws.onerror = no })
let seq = 0
const pending = new Map()
ws.onmessage = event => { const message = JSON.parse(event.data); if (message.id && pending.has(message.id)) { const [ok, no] = pending.get(message.id); pending.delete(message.id); message.error ? no(new Error(JSON.stringify(message.error))) : ok(message.result) } }
const call = (method, params = {}) => new Promise((ok, no) => { const id = ++seq; pending.set(id, [ok, no]); ws.send(JSON.stringify({ id, method, params })) })
await call('Runtime.enable'); await call('Page.enable'); await call('Network.enable')
await call('Emulation.setDeviceMetricsOverride', { width: 1440, height: 1000, deviceScaleFactor: 1, mobile: false })
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms))
async function js(expression) { const response = await call('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }); if (response.exceptionDetails) throw new Error(response.exceptionDetails.text); return response.result.value }
async function body() { return js('document.body?.innerText || ""') }
async function wait(check, label, timeout = 15000) { const until = Date.now() + timeout; while (Date.now() < until) { if (await check()) return; await sleep(150) } throw new Error(`Timeout ${label}\n${(await body()).slice(0, 2200)}`) }
async function nav(path) { await call('Page.navigate', { url: base + path }); await wait(() => js('document.readyState === "complete"'), 'navigation'); await sleep(400) }
async function click(text) { const clicked = await js(`(()=>{const e=[...document.querySelectorAll('button,a')].find(x=>x.offsetParent!==null&&x.textContent.includes(${JSON.stringify(text)}));if(!e)return false;e.click();return true})()`); if (!clicked) throw new Error(`Missing ${text}`); await sleep(200) }
async function setInput(index, value) { const changed = await js(`(()=>{const e=[...document.querySelectorAll('input')].filter(x=>x.offsetParent!==null)[${index}];if(!e)return false;Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(e,${JSON.stringify(value)});e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('blur',{bubbles:true}));return true})()`); if (!changed) throw new Error('Missing input ' + index); await sleep(100) }

await js('localStorage.clear(); sessionStorage.clear()'); await call('Network.clearBrowserCookies'); await nav('/login')
await setInput(0, username); await setInput(1, password); await click('Đăng nhập')
await wait(() => js('location.pathname !== "/login"'), 'login')
await nav('/profile')
await wait(async () => (await body()).includes('Lưu thay đổi'), 'profile')
const initial = await body()
if (!initial.includes('Chỉ được xem') && !initial.includes('Tên đăng nhập')) throw new Error('Readonly profile fields missing')

await setInput(0, '   '); await click('Lưu thay đổi'); await wait(async () => (await body()).includes('Vui lòng nhập họ và tên'), 'blank name validation')
await setInput(0, 'Tên hợp lệ'); await setInput(1, '09-123'); await click('Lưu thay đổi'); await wait(async () => (await body()).includes('8–15 chữ số'), 'phone validation')
await setInput(0, 'Hồ sơ Chrome 5M4'); await setInput(1, '+84987654321'); await click('Lưu thay đổi')
await wait(async () => (await body()).includes('Cập nhật hồ sơ thành công'), 'save success')
await wait(() => js('document.querySelector(".user-chip strong")?.textContent?.includes("Hồ sơ Chrome 5M4") === true'), 'header refresh')
console.log('CHROME_VALIDATION_AND_SAVE=PASS')

await nav('/profile')
await wait(async () => (await body()).includes('Hồ sơ Chrome 5M4'), 'reload name')
const values = await js(`[...document.querySelectorAll('input')].filter(x=>x.offsetParent!==null).slice(0,2).map(x=>x.value)`)
if (values[0] !== 'Hồ sơ Chrome 5M4' || values[1] !== '+84987654321') throw new Error('Saved values did not survive reload: ' + JSON.stringify(values))
if (!(await body()).includes('@example.test')) throw new Error('Managed email disappeared')
console.log('CHROME_AUTH_STORE_HEADER_RELOAD=PASS')
await js('localStorage.clear(); sessionStorage.clear()'); await call('Network.clearBrowserCookies'); await nav('/login')
await setInput(0, username); await setInput(1, password); await click('Đăng nhập')
await wait(() => js('location.pathname !== "/login"'), 'login after profile update')
await nav('/profile'); await wait(async () => (await body()).includes('Hồ sơ Chrome 5M4'), 'profile after fresh login')
console.log('CHROME_LOGIN_AFTER_UPDATE=PASS')
console.log('CHROME_5M4=PASS')
ws.close()
