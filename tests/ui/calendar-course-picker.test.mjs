import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {JSDOM} from 'jsdom';
test('hover displays enrolled courses, only cancellable course has trash; no selection controls',()=>{
 const dom=new JSDOM('<div id="app"><button data-cal-day="2026-12-03" data-cal-mode="mine">3</button><button data-cal-day="2026-12-01" data-cal-mode="mine">1</button></div>',{runScripts:'outside-only',url:'http://localhost'}),w=dom.window;
 w.state={page:'mine',user:{id:2},my:[{id:24,name:'尚未研習',canCancel:true},{id:25,name:'已研習',canCancel:false},{id:26,name:'舊資料無資格欄位'}]};w.scheduleOf=()=>({openDate:'2026-12-02',closeDate:'2026-12-14'});w.escapeHtml=s=>s;
 try{w.eval(readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/js/calendar-course-picker.js',import.meta.url),'utf8'));const buttons=w.document.querySelectorAll('[data-cal-day]');buttons[1].dispatchEvent(new w.MouseEvent('mouseover',{bubbles:true}));assert.equal(w.document.querySelector('[data-day-course-picker]'),null);buttons[0].dispatchEvent(new w.MouseEvent('mouseover',{bubbles:true}));const panel=w.document.querySelector('[data-day-course-picker]');assert.ok(panel);assert.match(panel.textContent,/尚未研習/);assert.match(panel.textContent,/已研習/);assert.equal(panel.querySelectorAll('input[type=checkbox]').length,0);assert.equal(panel.querySelector('[data-apply-course-selection]'),null);const trash=panel.querySelectorAll('[data-course-cancel]');assert.equal(trash.length,1);assert.equal(trash[0].dataset.courseCancel,'24');assert.ok(trash[0].querySelector('svg'));}
 finally{w.close();}
});
