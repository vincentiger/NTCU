import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {JSDOM} from 'jsdom';
const source=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/js/app.js',import.meta.url),'utf8');
const fn=source.slice(source.indexOf('function minePage()'),source.indexOf('function progressPage()'));
test('my courses lists newest enrollment first without schedules and retains course links and filters',()=>{
 const dom=new JSDOM('',{runScripts:'outside-only'}),w=dom.window;
 w.state={demoPreview:false,calendar:{mine:{month:'1999-01',day:'1999-01-01',keyword:'',category:'全部',status:'全部'}},my:[{id:1,name:'較早課程',category:'語言',description:'文字',enrolledUtc:'2026-11-01T00:00:00Z',watchedSeconds:0,requiredSeconds:60,bestScore:-1,canCancel:true},{id:2,name:'最近課程',category:'文化',description:'說明',enrolledUtc:'2026-11-30T00:00:00Z',watchedSeconds:10,requiredSeconds:60,bestScore:-1,canCancel:false}]};w.head=(t,d)=>`<header>${t} ${d}</header>`;w.escapeHtml=s=>String(s??'');w.fmtTime=n=>String(n);
 try{w.eval(fn);let html=w.minePage();assert.ok(html.indexOf('最近課程')<html.indexOf('較早課程'));assert.doesNotMatch(html,/cal-grid|data-cal-day|開放期間|上課日期/);assert.match(html,/data-course-reminder="1"/);assert.match(html,/data-course-cancel="1"/);assert.doesNotMatch(html,/data-course-cancel="2"/);assert.match(html,/data-demo-detail="2"/);assert.match(html,/data-action="open-course"/);
 w.state.calendar.mine.keyword='較早';html=w.minePage();assert.match(html,/較早課程/);assert.doesNotMatch(html,/最近課程/);
 w.state.calendar.mine.keyword='';w.state.calendar.mine.status='修習中';html=w.minePage();assert.match(html,/最近課程/);assert.doesNotMatch(html,/較早課程/);
 }finally{w.close();}
});
test('pagination shows ten per page, resets on filters and clamps after removal',()=>{
 const dom=new JSDOM('',{runScripts:'outside-only'}),w=dom.window;w.state={demoPreview:false,calendar:{mine:{keyword:'',category:'全部',status:'全部'}},my:Array.from({length:23},(_,i)=>({id:i+1,name:`課程${i+1}`,category:'文化',description:'',enrolledUtc:new Date(Date.UTC(2026,10,i+1)).toISOString(),watchedSeconds:0,requiredSeconds:60,bestScore:-1,canCancel:true}))};w.head=()=>'';w.escapeHtml=s=>String(s??'');w.fmtTime=String;
 const render=()=>{w.document.body.innerHTML=w.minePage();return w.document;};
 try{w.eval(fn);let d=render();assert.equal(d.querySelectorAll('article.cal-course').length,10);assert.ok(d.querySelector('.my-course-scroll'));assert.equal(d.querySelector('[data-my-course-page="0"]').disabled,true);w.state.calendar.mine.listPage=3;d=render();assert.equal(d.querySelectorAll('article.cal-course').length,3);assert.match(d.querySelector('.my-course-pagination').textContent,/21.*23/);w.state.calendar.mine.keyword='課程23';d=render();assert.equal(w.state.calendar.mine.listPage,1);assert.equal(d.querySelectorAll('article.cal-course').length,1);w.state.calendar.mine.keyword='';render();w.state.calendar.mine.listPage=3;w.state.my=w.state.my.slice(0,10);d=render();assert.equal(w.state.calendar.mine.listPage,1);assert.equal(d.querySelectorAll('article.cal-course').length,10);}
 finally{w.close();}
});

test('course list shows awarded hours and score with description capped at 100 characters',()=>{const dom=new JSDOM('',{runScripts:'outside-only'}),w=dom.window;w.state={demoPreview:false,calendar:{mine:{keyword:'',category:'全部',status:'全部'}},my:[{id:1,name:'課程',description:'文'.repeat(130),category:'文化',awardedHours:1.5,bestScore:85,watchedSeconds:5400,requiredSeconds:5400}]};w.head=()=>'';w.escapeHtml=s=>String(s??'');w.fmtTime=String;try{w.eval(fn);const html=w.minePage();assert.match(html,/1.5 小時/);assert.match(html,/85 分/);assert.ok(html.includes('文'.repeat(100)+' . . . .'));assert.ok(!html.includes('文'.repeat(101)));}finally{w.close();}});
