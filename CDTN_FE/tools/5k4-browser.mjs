const base='http://localhost:5192', prefix=process.argv[2], password='Membership5K2!2026'
if(!prefix) throw new Error('Missing fixture prefix')
const pages=await (await fetch('http://127.0.0.1:9228/json/list')).json(); const ws=new WebSocket(pages[0].webSocketDebuggerUrl)
await new Promise((ok,no)=>{ws.onopen=ok;ws.onerror=no}); let seq=0; const pending=new Map()
ws.onmessage=e=>{const m=JSON.parse(e.data);if(m.id&&pending.has(m.id)){const [ok,no]=pending.get(m.id);pending.delete(m.id);m.error?no(new Error(JSON.stringify(m.error))):ok(m.result)}}
const call=(method,params={})=>new Promise((ok,no)=>{const id=++seq;pending.set(id,[ok,no]);ws.send(JSON.stringify({id,method,params}))})
await call('Runtime.enable'); await call('Page.enable'); await call('Network.enable'); await call('Network.clearBrowserCookies')
const sleep=ms=>new Promise(r=>setTimeout(r,ms)); async function js(expression){const r=await call('Runtime.evaluate',{expression,awaitPromise:true,returnByValue:true});if(r.exceptionDetails)throw new Error(r.exceptionDetails.text);return r.result.value}
async function wait(fn,label){for(let i=0;i<100;i++){if(await fn())return;await sleep(150)}throw new Error('Timeout '+label)}
async function nav(path){await call('Page.navigate',{url:base+path});await wait(()=>js('document.readyState==="complete"'),'nav');await sleep(400)}
async function body(){return js('document.body?.innerText||""')} async function waitText(x){await wait(async()=>(await body()).includes(x),x)}
async function input(placeholder,value){if(!await js(`(()=>{const e=[...document.querySelectorAll('input')].find(x=>x.placeholder===${JSON.stringify(placeholder)});if(!e)return false;Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(e,${JSON.stringify(value)});e.dispatchEvent(new Event('input',{bubbles:true}));return true})()`))throw new Error('input '+placeholder)}
async function click(text,last=false){if(!await js(`(()=>{const a=[...document.querySelectorAll('button,a')].filter(e=>e.offsetParent!==null&&e.textContent.includes(${JSON.stringify(text)}));const e=a[${last?'a.length-1':'0'}];if(!e)return false;e.click();return true})()`))throw new Error('click '+text);await sleep(350)}
async function login(user){await nav('/login');await input('Nhập tên đăng nhập',user);await input('Nhập mật khẩu',password);await click('Đăng nhập');await wait(()=>js('location.pathname!=="/login"'),'login')}
async function logout(){await js('localStorage.clear();sessionStorage.clear()');await call('Network.clearBrowserCookies')}
await nav('/'); await js('localStorage.clear();sessionStorage.clear()')
await login(prefix+'s0')
await nav('/student/classes'); await waitText(prefix)
if(!await js(`(()=>{const e=[...document.querySelectorAll('*')].find(x=>x.children.length===0&&x.textContent.includes('${prefix}'));if(!e)return false;(e.closest('tr,.el-card')||e).click();return true})()`)) throw new Error('class row')
await wait(()=>js('/^\\/student\\/classes\\/\\d+$/.test(location.pathname)'),'class detail')
const classId=await js(`Number(location.pathname.split('/').at(-1))`)
await nav(`/student/classes/${classId}/my-group`)
if(!process.argv.includes('--resume')){await waitText('Chuyển trưởng nhóm'); await click('Chuyển trưởng nhóm')
 await js(`document.querySelector('.leader-select .el-select__wrapper').click()`); await sleep(250)
 if(!await js(`(()=>{const e=[...document.querySelectorAll('.el-select-dropdown__item')].find(x=>x.offsetParent!==null&&x.textContent.includes('${prefix}s1'));if(!e)return false;e.click();return true})()`))throw new Error('member option')
 await click('Xác nhận chuyển',true); await waitText('Đã chuyển quyền trưởng nhóm')}
await waitText('Rời nhóm')
if(await js(`[...document.querySelectorAll('button')].some(x=>x.offsetParent!==null&&x.textContent.includes('Chuyển trưởng nhóm'))`))throw new Error('Old leader still has transfer action')
console.log('A_AFTER_TRANSFER=member;leave-visible;leader-actions-hidden')
await logout(); await login(prefix+'s1'); await nav(`/student/classes/${classId}/my-group`); await waitText('Mời thành viên')
console.log('B_AFTER_TRANSFER=leader;invite-management-visible')
await logout(); await login(prefix+'s0'); await nav(`/student/classes/${classId}/my-group`); await click('Rời nhóm'); await waitText('Xác nhận rời nhóm'); await click('Rời nhóm',true); await waitText('Bạn chưa có nhóm trong lớp này')
console.log('A_AFTER_LEAVE=no-group')
await logout(); await login(prefix+'s1'); await nav(`/student/classes/${classId}/my-group`); await waitText('Đang bổ sung thành viên')
const b=await body(); if(b.includes('Bắt đầu thực hiện'))throw new Error('canStart should be false')
await nav('/notifications'); await waitText('Nhóm đã chuyển trưởng nhóm'); await waitText('Thành viên đã rời nhóm')
console.log('B_FINAL=one-member;awaiting-members;cannot-start;notifications-visible')
console.log('CLASS_ID='+classId); console.log('BROWSER_5K4_CORE=PASS'); ws.close()
