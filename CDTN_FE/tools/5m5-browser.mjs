const base = process.env.UI_BASE || 'http://127.0.0.1:5205'
const debug = process.env.CHROME_DEBUG || 'http://127.0.0.1:9235'
const [username, mode] = process.argv.slice(2)
const password = 'Dashboard5M5!2026'
if (!username || !mode) throw new Error('username and mode are required')
const pages = await (await fetch(debug + '/json/list')).json(); const page = pages.find(x => x.type === 'page')
const ws = new WebSocket(page.webSocketDebuggerUrl); await new Promise((ok,no)=>{ws.onopen=ok;ws.onerror=no})
let id=0; const pending=new Map(); ws.onmessage=e=>{const m=JSON.parse(e.data);if(m.id&&pending.has(m.id)){const [ok,no]=pending.get(m.id);pending.delete(m.id);m.error?no(new Error(JSON.stringify(m.error))):ok(m.result)}}
const call=(method,params={})=>new Promise((ok,no)=>{const n=++id;pending.set(n,[ok,no]);ws.send(JSON.stringify({id:n,method,params}))})
await call('Runtime.enable'); await call('Page.enable'); await call('Network.enable'); await call('Emulation.setDeviceMetricsOverride',{width:1440,height:1000,deviceScaleFactor:1,mobile:false})
const sleep=ms=>new Promise(r=>setTimeout(r,ms)); async function js(expression){const r=await call('Runtime.evaluate',{expression,awaitPromise:true,returnByValue:true});if(r.exceptionDetails)throw new Error(r.exceptionDetails.text);return r.result.value}
async function text(){return js('document.body?.innerText || ""')} async function wait(fn,label){for(let i=0;i<100;i++){if(await fn())return;await sleep(150)}throw new Error('Timeout '+label+'\n'+(await text()).slice(0,2500))}
async function nav(path){await call('Page.navigate',{url:base+path});await wait(()=>js('document.readyState==="complete"'),'navigate');await sleep(500)}
async function input(i,value){const ok=await js(`(()=>{const e=[...document.querySelectorAll('input')].filter(x=>x.offsetParent!==null)[${i}];if(!e)return false;Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(e,${JSON.stringify(value)});e.dispatchEvent(new Event('input',{bubbles:true}));return true})()`);if(!ok)throw new Error('input missing')}
await js('localStorage.clear();sessionStorage.clear()'); await call('Network.clearBrowserCookies'); await nav('/login'); await input(0,username); await input(1,password); await js('document.querySelector("form")?.requestSubmit()'); await wait(()=>js('location.pathname!=="/login"'),'login'); await nav('/dashboard'); await wait(async()=>{const t=await text();return t.includes('Lớp chuyên đề')||t.includes('Chưa có dữ liệu trong phạm vi')} ,'dashboard')
if(mode==='admin'){
  await js(`(()=>{const e=document.querySelector('.class-filter .el-select__wrapper');if(!e)return false;e.click();return true})()`); await sleep(300)
  const selected=await js(`(()=>{const e=[...document.querySelectorAll('.el-select-dropdown__item')].find(x=>x.textContent.includes('Dashboard MAIN'));if(!e)return false;e.click();return true})()`); if(!selected)throw new Error('Admin class option missing'); await sleep(700)
  const t=await text(); if(!t.includes('Dashboard MAIN')||!t.includes('Yêu cầu chờ duyệt')) throw new Error('Admin filtered dashboard missing')
  console.log('CHROME_ADMIN_FILTER=PASS')
}else if(mode==='assigned'){
  const t=await text(); for(const value of ['Lớp chuyên đề','Chủ đề','Yêu cầu chờ duyệt','Nhóm sinh viên hoạt động','Tiến độ thực hiện'])if(!t.includes(value))throw new Error('Missing '+value)
  const cards=await js(`[...document.querySelectorAll('.stat-card')].map(x=>({label:x.querySelector('span')?.textContent,value:x.querySelector('strong')?.textContent}))`); const map=Object.fromEntries(cards.map(x=>[x.label,x.value])); if(map['Lớp chuyên đề']!=='1'||map['Chủ đề']!=='2'||map['Yêu cầu chờ duyệt']!=='2'||map['Nhóm sinh viên hoạt động']!=='2'||map['Assignment hiệu lực']!=='2')throw new Error('Assigned counts '+JSON.stringify(map)); console.log('CHROME_ASSIGNED_SCOPE=PASS')
}else if(mode==='outsider'){
  const t=await text(); if(!t.includes('Chưa có dữ liệu trong phạm vi'))throw new Error('Outsider empty state missing'); console.log('CHROME_OUTSIDER_EMPTY=PASS')
}
ws.close()
