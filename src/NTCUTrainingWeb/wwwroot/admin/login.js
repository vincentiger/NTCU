'use strict';
(async()=>{
 const session=await fetch('/api/admin/auth/session',{credentials:'same-origin'});
 const current=await session.json();
 if(current.user){location.replace('/admin-acorn-ecommerce/Dashboard.html');return;}
 document.getElementById('adminLoginForm').addEventListener('submit',async e=>{
   e.preventDefault();const err=document.getElementById('loginError');err.classList.add('hidden');
   const button=e.target.querySelector('button');button.disabled=true;
   try{
     const response=await fetch('/api/admin/auth/login',{method:'POST',credentials:'same-origin',headers:{'Content-Type':'application/json','X-CSRF-TOKEN':current.csrf},body:JSON.stringify({email:document.getElementById('email').value,password:document.getElementById('password').value})});
     const data=await response.json();
     if(!response.ok)throw new Error(data.error||`HTTP ${response.status}`);
     location.replace('/admin-acorn-ecommerce/Dashboard.html');
   }catch(error){err.textContent=error.message;err.classList.remove('hidden');button.disabled=false;}
 });
})().catch(()=>{const e=document.getElementById('loginError');e.textContent='連線失敗，請檢查網站是否已啟動。';e.classList.remove('hidden')});
