(function(){'use strict';
const labels={dashboard:'管理總覽',courses:'課程管理',videos:'影音教材',students:'學員管理',exams:'線上測驗',surveys:'滿意度問卷',certificates:'學習成果與證明',reports:'統計報表',roles:'角色與稽核'};
const rows={
courses:[['C-001','原住民族教育入門','原住民族教育','進行中'],['C-002','多元文化與族群教育','多元文化教育','啟用'],['C-003','文化回應式教學設計','教學實務','草稿']],
videos:[['202401002','吉娃斯的奇幻冒險','01:40','啟用'],['V-002','多元文化與族群教育','16:48','啟用'],['V-003','文化回應式教學設計','00:00','草稿']],
students:[['S-001','王小明','2 門課程','進行中'],['S-002','陳美華','3 門課程','已完成'],['S-003','林雅婷','1 門課程','進行中']],
exams:[['E-001','原住民族教育入門','及格標準 70 分','啟用'],['E-002','多元文化與族群教育','及格標準 80 分','啟用'],['E-003','文化回應式教學設計','尚未發佈','草稿']],
surveys:[['Q-001','原住民族教育入門','九題滿意度問卷','啟用'],['Q-002','多元文化與族群教育','九題滿意度問卷','啟用'],['Q-003','文化回應式教學設計','尚未發佈','草稿']],
certificates:[['P-001','王小明','原住民族教育入門','待審核'],['P-002','陳美華','多元文化與族群教育','已完成'],['P-003','林雅婷','原住民族教育入門','進行中']],
reports:[['R-001','學員參與統計','研習人次與出席','已完成'],['R-002','問卷滿意度分析','各課程平均分數','進行中'],['R-003','完訓及證明核發','計畫結案指標','待審核']],
roles:[['ROLE-1','系統管理員','全部模組','啟用'],['ROLE-2','課程管理員','課程、教材','啟用'],['ROLE-3','評鑑人員','報表、問卷','啟用']]};
const headers={courses:['課程編號','課程名稱','課程類別','狀態'],videos:['影片編號','影片名稱','影片長度','狀態'],students:['學員編號','學員姓名','修課概況','狀態'],exams:['測驗編號','對應課程','測驗條件','狀態'],surveys:['問卷編號','對應課程','題目規格','狀態'],certificates:['紀錄編號','學員姓名','課程名稱','狀態'],reports:['報表編號','報表名稱','說明','狀態'],roles:['角色編號','角色名稱','權限範圍','狀態']};
let active='dashboard';
const $=id=>document.getElementById(id);
function escape(s){return String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));}
function paintDashboard(){
 const stats=[['學員總數','126','♙'],['開設課程','4','▤'],['觀看工作階段','463','◷'],['有效觀看小時','286','◴'],['完訓人次','84','✓'],['問卷已填','108','▱']];
 $('ntcu-stats').innerHTML=stats.map(x=>`<div class="col-6 col-md-4 col-lg-2"><div class="card h-100 hover-scale-up cursor-pointer"><div class="card-body text-center py-4"><span class="ntcu-stat-icon">${x[2]}</span><div class="text-muted text-extra-small mb-1">${x[0]}</div><div class="ntcu-stat-value">${x[1]}</div></div></div></div>`).join('');
 $('ntcu-recent').innerHTML=[['原住民族教育入門','報名中','今天 09:30'],['多元文化與族群教育','進行中','昨天 15:15'],['文化回應式教學設計','待審核','11 月 20 日'],['影片教材字幕檢查','處理中','11 月 19 日']].map(x=>`<div class="ntcu-recent-row"><div><div class="ntcu-activity-name">${x[0]}</div><div class="ntcu-sub">${x[2]}</div></div><span class="ntcu-pill">${x[1]}</span></div>`).join('');
 $('ntcu-popular').innerHTML=rows.courses.map((x,i)=>`<div class="ntcu-recent-row"><span>${x[1]}</span><span class="ntcu-pill">${[86,72,51][i]} 次觀看</span></div>`).join('');
 $('ntcu-todos').innerHTML=[['待審核課程','2'],['待確認證明','3'],['待處理問卷意見','5'],['字幕尚未上傳','1']].map(x=>`<div class="ntcu-recent-row"><span>${x[0]}</span><span class="ntcu-pill">${x[1]} 筆</span></div>`).join('');
 if(window.Chart){const ctx=$('ntcu-chart').getContext('2d');if(window.ntcuChart)window.ntcuChart.destroy();window.ntcuChart=new Chart(ctx,{type:'bar',data:{labels:['1 月','2 月','3 月','4 月','5 月','6 月'],datasets:[{label:'研習參與人次',data:[46,58,72,65,96,84],backgroundColor:'rgba(20,171,101,.15)',borderColor:'#13a56b',borderWidth:2}]},options:{maintainAspectRatio:false,legend:{display:false},scales:{yAxes:[{ticks:{beginAtZero:true}}]}}});}
}
function paintList(){const key=$('ntcu-keyword').value.trim().toLowerCase(),state=$('ntcu-filter').value,cols=headers[active]||[];
$('ntcu-list-title').textContent=labels[active]+'清單';$('ntcu-thead').innerHTML='<tr>'+cols.map(x=>`<th scope="col">${escape(x)}</th>`).join('')+'<th scope="col">操作</th></tr>';
const data=(rows[active]||[]).filter(r=>(!key||r.join(' ').toLowerCase().includes(key))&&(!state||r[3]===state));$('ntcu-count').textContent=`符合 ${data.length} 筆 / 展示 ${(rows[active]||[]).length} 筆`;
$('ntcu-tbody').innerHTML=data.map((r,i)=>`<tr>${r.map((x,j)=>`<td>${j===3?'<span class="ntcu-pill">'+escape(x)+'</span>':escape(x)}</td>`).join('')}<td><button type="button" class="btn btn-sm btn-outline-primary ntcu-action-btn" data-view="${escape(r[0])}">查看 / 編輯</button></td></tr>`).join('');$('ntcu-empty').hidden=!!data.length;
}
function navigate(k){if(!labels[k])k='dashboard';active=k;document.title=labels[k]+'｜原住民族教育師資研習平台';$('ntcu-page-title').textContent=k==='dashboard'?'歡迎回來，管理員！':labels[k];$('ntcu-dashboard-panel').hidden=k!=='dashboard';$('ntcu-list-panel').hidden=k==='dashboard';document.querySelectorAll('#menu a[data-panel]').forEach(a=>{const on=a.dataset.panel===k;a.setAttribute('aria-current',on?'page':'false');a.closest('li').classList.toggle('active',on)});if(k==='dashboard')paintDashboard();else{$('ntcu-keyword').value='';$('ntcu-filter').value='';paintList()}window.scrollTo?.(0,0);}
document.addEventListener('click',e=>{const nav=e.target.closest('#menu a[data-panel]');if(nav){e.preventDefault();location.hash=nav.dataset.panel;return;}const view=e.target.closest('button[data-view]');if(view){const row=(rows[active]||[]).find(x=>x[0]===view.dataset.view);if(row)alert('展示資料預覽（未儲存）\n\n'+headers[active].map((h,i)=>h+'：'+row[i]).join('\n'));}});
$('ntcu-keyword').addEventListener('input',paintList);$('ntcu-filter').addEventListener('change',paintList);$('ntcu-reset').addEventListener('click',()=>{$('ntcu-keyword').value='';$('ntcu-filter').value='';paintList()});$('ntcu-add').addEventListener('click',()=>alert('此為已登入情境的 UI 展示版。正式新增資料需連接原系統後端 API 與 RBAC 權限。'));
window.addEventListener('hashchange',()=>navigate(location.hash.slice(1)));navigate(location.hash.slice(1));
})();