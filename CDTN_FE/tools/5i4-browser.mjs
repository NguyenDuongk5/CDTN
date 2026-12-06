const base = 'http://localhost:5184'
const f = { prefix:'ui5i420261113120744574', password:'Flow5I4!2026', admin:'ui5i420261113120744574admin', main:'ui5i420261113120744574main', deadline:'ui5i420261113120744574deadline', noDeadline:'ui5i420261113120744574null', manual:'ui5i420261113120744574manual', classId:140, firstRequestId:186, secondRequestId:187, manualClassId:141, manualGroupId:116, manualRequestId:188 }
const mode = process.argv[2] ?? 'configure'
const pages = await (await fetch('http://127.0.0.1:9223/json/list')).json()
const page = pages.find(x => x.type === 'page' && x.url.startsWith(base)) ?? pages.find(x => x.type === 'page')
if (!page) throw new Error('No Chrome page target')
const ws = new WebSocket(page.webSocketDebuggerUrl)
await new Promise((ok,no)=>{ws.onopen=ok;ws.onerror=no})
let id=0; const pending=new Map()
ws.onmessage=e=>{const m=JSON.parse(e.data);if(m.id&&pending.has(m.id)){const [ok,no]=pending.get(m.id);pending.delete(m.id);m.error?no(new Error(JSON.stringify(m.error))):ok(m.result)}}
function call(method,params={}){return new Promise((ok,no)=>{const n=++id;pending.set(n,[ok,no]);ws.send(JSON.stringify({id:n,method,params}))})}
await call('Runtime.enable'); await call('Page.enable'); await call('Network.enable')
const sleep=ms=>new Promise(r=>setTimeout(r,ms))
async function evalJs(expression){const r=await call('Runtime.evaluate',{expression,awaitPromise:true,returnByValue:true});if(r.exceptionDetails)throw new Error(r.exceptionDetails.text);return r.result.value}
async function waitFor(fn,label,timeout=15000){const end=Date.now()+timeout;while(Date.now()<end){if(await fn())return;await sleep(150)}throw new Error('Timeout: '+label+' BODY='+((await text()).slice(0,1200)))}
async function text(){return await evalJs('document.body?.innerText||""')}
async function waitText(value){await waitFor(async()=>(await text()).includes(value),'text '+value)}
async function nav(path){await call('Page.navigate',{url:base+path});await waitFor(async()=>await evalJs('document.readyState==="complete"'),'navigation');await sleep(500)}
async function setInput(placeholder,value){const ok=await evalJs(`(()=>{const e=[...document.querySelectorAll('input,textarea')].find(x=>x.placeholder===${JSON.stringify(placeholder)});if(!e)return false;const p=e instanceof HTMLTextAreaElement?HTMLTextAreaElement.prototype:HTMLInputElement.prototype;Object.getOwnPropertyDescriptor(p,'value').set.call(e,${JSON.stringify(value)});e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}));return true})()`);if(!ok)throw new Error('Input not found '+placeholder)}
async function clickText(value,last=false){const ok=await evalJs(`(()=>{const es=[...document.querySelectorAll('button,a,[role=tab]')].filter(e=>e.offsetParent!==null&&e.textContent.trim().includes(${JSON.stringify(value)}));const e=es[${last?'es.length-1':'0'}];if(!e)return false;e.click();return true})()`);if(!ok)throw new Error('Clickable not found '+value);await sleep(350)}
async function clickRow(rowText,buttonText){const ok=await evalJs(`(()=>{const row=[...document.querySelectorAll('tr')].find(r=>r.innerText.includes(${JSON.stringify(rowText)}));if(!row)return false;const b=[...row.querySelectorAll('button,a')].find(x=>x.textContent.trim().includes(${JSON.stringify(buttonText)}));if(!b)return false;b.click();return true})()`);if(!ok)throw new Error('Row action not found '+rowText+'/'+buttonText);await sleep(400)}
async function setDuration(value){const ok=await evalJs(`(()=>{const label=[...document.querySelectorAll('.el-form-item__label')].find(x=>x.textContent.includes('Thời lượng giữ chỗ'));const item=label?.closest('.el-form-item');const e=item?.querySelector('input');if(!e)return false;const setter=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set;setter.call(e,${JSON.stringify(value)});e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}));e.blur();return true})()`);if(!ok)throw new Error('Duration input not found');await sleep(200)}
async function durationValue(){return await evalJs(`(()=>{const label=[...document.querySelectorAll('.el-form-item__label')].find(x=>x.textContent.includes('Thời lượng giữ chỗ'));return label?.closest('.el-form-item')?.querySelector('input')?.value??null})()`)}
async function login(user){await evalJs('localStorage.clear();sessionStorage.clear()');await call('Network.clearBrowserCookies');await nav('/login');await setInput('Nhập tên đăng nhập',user);await setInput('Nhập mật khẩu',f.password);await clickText('Đăng nhập');await waitFor(async()=>!(await evalJs('location.pathname')).includes('/login'),'login '+user);console.log('LOGIN='+user)}
async function logout(){await evalJs('localStorage.clear();sessionStorage.clear()');await call('Network.clearBrowserCookies');await nav('/login')}
async function editDuration(value){await nav(`/admin/classes/${f.classId}`);await waitText('Sửa thông tin');await clickText('Sửa thông tin');await waitText('Thời lượng giữ chỗ (giờ)');await setDuration(value);await clickText('Lưu',true);await waitFor(async()=>!(await text()).includes('Sửa thông tin lớp'),'edit dialog close');await sleep(300)}
async function approve(topicSuffix){const topic=f.prefix+' topic '+topicSuffix;await nav(`/lecturer/classes/${f.classId}`);await clickText('Yêu cầu của sinh viên');await waitText(topic);await clickRow(topic,'Duyệt');await waitText('Xác nhận duyệt');await clickText('Xác nhận duyệt',true);await waitText('Đã duyệt yêu cầu')}

if(mode==='configure'){
  await login(f.admin); await nav(`/admin/classes/${f.classId}`); await clickText('Sửa thông tin'); await waitText('Thời lượng giữ chỗ (giờ)')
  for(const value of ['0','2161','1.5']){await setDuration(value);console.log(`INVALID_${value.replace('.','_')}_INPUT_VALUE=${await durationValue()}`)}
  await setDuration('24'); await clickText('Lưu',true); await waitText('24 giờ từ lúc duyệt'); console.log('CONFIG_24_UI=PASS')
  await clickText('Sửa thông tin'); await waitText('Thời lượng giữ chỗ (giờ)'); if(await durationValue()!=='24')throw new Error('24 not persisted in reopened form'); console.log('CONFIG_REOPEN_24_UI=PASS'); await clickText('Hủy',true); await logout()
  await login(f.main); await approve('FIRST'); console.log('FIRST_APPROVAL_UI=PASS'); await logout()
  await login(f.admin); await editDuration(''); await waitText('Chỉ giải phóng thủ công'); console.log('CONFIG_CLEAR_NULL_UI=PASS'); await logout()
  await login(f.main); await approve('SECOND'); console.log('SECOND_APPROVAL_NULL_UI=PASS'); await logout()
  await login(f.deadline); await nav(`/student/classes/${f.classId}/my-group`); await waitText('Bắt đầu thực hiện'); const before=await text(); if(!before.includes('Hạn giữ chỗ'))throw new Error('Deadline missing'); console.log('BEFORE_DEADLINE_UI=START_VISIBLE;DEADLINE_VISIBLE');
}
if(mode==='expired'){
  await login(f.deadline); await nav(`/student/classes/${f.classId}/my-group`); await waitText('Đã hết hạn, đang chờ giải phóng'); if((await text()).includes('Bắt đầu thực hiện'))throw new Error('Start still visible at deadline'); console.log('AT_DEADLINE_UI=EXPIRED_PENDING_VISIBLE;START_HIDDEN');
}
if(mode==='stale'){
  const { execFileSync } = await import('node:child_process')
  await login(f.noDeadline); await nav(`/student/classes/${f.classId}/my-group`); await waitText('Bắt đầu thực hiện')
  execFileSync('dotnet',['run','--project','.\\tools\\ReservationDeadlineBrowserHarness\\ReservationDeadlineBrowserHarness.csproj','--no-build','--','due',String(f.secondRequestId)],{cwd:process.cwd(),stdio:'pipe'})
  await clickText('Bắt đầu thực hiện'); await waitText('Xác nhận bắt đầu'); await clickText('Bắt đầu thực hiện',true); await waitText('Thời hạn giữ chỗ đã hết'); await waitText('Đã hết hạn, đang chờ giải phóng'); console.log('STALE_START_UI=RESERVATION_EXPIRED/RELOADED')
}
if(mode==='released'){
  await login(f.deadline); await nav(`/student/classes/${f.classId}/my-group`); await waitText('Bạn chưa có nhóm trong lớp này'); console.log('AFTER_WORKER_MY_GROUP=NULL'); await nav(`/student/classes/${f.classId}/requests/${f.firstRequestId}`); await waitText('Đã duyệt'); await waitText('Đã giải phóng chỗ do hết hạn'); console.log('EXPIRED_HISTORY_UI=APPROVED/EXPIRED_LABEL/TIME_REASON'); await logout()
  await login(f.main); await nav(`/lecturer/classes/${f.manualClassId}`); await clickText('Nhóm sinh viên & tiến độ'); await clickText('Chi tiết'); await waitText('Giải phóng chỗ đã giữ'); await clickText('Giải phóng chỗ đã giữ'); await waitText('Nhóm sẽ bị giải tán'); const ok=await evalJs(`(()=>{const es=[...document.querySelectorAll('textarea')].filter(x=>x.offsetParent!==null);const e=es.at(-1);if(!e)return false;Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype,'value').set.call(e,'Giải phóng thủ công fixture 5I4');e.dispatchEvent(new Event('input',{bubbles:true}));return true})()`);if(!ok)throw new Error('Reason textarea missing');await clickText('Giải phóng chỗ đã giữ',true);await waitText('Đã giải phóng chỗ đã giữ');console.log('MANUAL_RELEASE_UI=PASS');await logout()
  await login(f.manual);await nav(`/student/classes/${f.manualClassId}/requests/${f.manualRequestId}`);await waitText('Đã duyệt');await waitText('Đã giải phóng chỗ');if((await text()).includes('Đã giải phóng chỗ do hết hạn'))throw new Error('Manual rendered as expired');console.log('MANUAL_HISTORY_UI=APPROVED/MANUAL_LABEL/TIME_REASON')
}
if(mode==='lecturer-history'){
  await login(f.main); await nav(`/lecturer/classes/${f.classId}`); await clickText('Nhóm sinh viên & tiến độ'); await clickText('Chi tiết'); await waitText('Đã giải phóng chỗ do hết hạn'); console.log('LECTURER_EXPIRED_HISTORY_UI=PASS');
  await nav(`/lecturer/classes/${f.manualClassId}`); await clickText('Nhóm sinh viên & tiến độ'); await clickText('Chi tiết'); await waitText('Đã giải phóng chỗ'); if((await text()).includes('Đã giải phóng chỗ do hết hạn'))throw new Error('Manual lecturer history rendered expired'); console.log('LECTURER_MANUAL_HISTORY_UI=PASS')
}
console.log('BROWSER_MODE_'+mode.toUpperCase()+'=PASS'); ws.close()
