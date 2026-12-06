const base='http://localhost:5215/api', prefix=process.argv[2], password='Membership5K2!2026'
async function login(username){const r=await fetch(base+'/auth/login',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({username,password})});const j=await r.json();if(!r.ok)throw new Error(JSON.stringify(j));return j.data.accessToken}
async function req(token,path,options={}){const r=await fetch(base+path,{...options,headers:{authorization:`Bearer ${token}`,'content-type':'application/json',...(options.headers||{})}});const text=await r.text();const j=text?JSON.parse(text):null;if(!r.ok)throw new Error(`${r.status} ${text}`);return {status:r.status,body:j}}
const admin=await login(prefix+'admin'), leader=await login(prefix+'s0')
const classes=(await req(leader,`/student/classes?page=1&pageSize=20&keyword=${prefix}`)).body.data.items
const classId=classes[0].id
const students=(await req(admin,`/admin/students?page=1&pageSize=20&keyword=${prefix}s2`)).body.data.items
const c=students.find(x=>x.username===prefix+'s2')||students[0]; if(!c)throw new Error('C not found')
const add=await req(admin,`/admin/classes/${classId}/students`,{method:'POST',body:JSON.stringify({studentIds:[c.id]})})
const candidates=(await req(leader,`/student/classes/${classId}/my-group/invitation-candidates?page=1&pageSize=20&keyword=${prefix}s2`)).body.data.items
const candidate=candidates[0];if(!candidate)throw new Error('C candidate not found')
const invite=await req(leader,`/student/classes/${classId}/my-group/invitations`,{method:'POST',body:JSON.stringify({studentId:candidate.studentId})})
console.log(JSON.stringify({classId,cStudentId:candidate.studentId,addStatus:add.status,inviteStatus:invite.status,invitationId:invite.body.data.id,invitedById:invite.body.data.invitedById,status:invite.body.data.status}))
