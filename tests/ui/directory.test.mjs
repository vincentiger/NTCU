import {JSDOM} from 'jsdom';import {readFileSync} from 'node:fs';import {test} from 'node:test';import assert from 'node:assert/strict';
test('directory fields support multiple units, remove, and preserve legacy text',async()=>{
 const dom=new JSDOM('<form><label><input name="instructor" value="舊教師"></label><label><input name="organizer" value="舊單位"></label></form>',{runScripts:'outside-only'});const d=dom.window.document;
 dom.window.eval(readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/admin-acorn-ecommerce/js/ntcu-directory.js',import.meta.url),'utf8'));
 const api=async path=>path.endsWith('teachers')?[{id:3,name:'教師甲'}]:[{id:1,name:'單位甲'},{id:2,name:'單位乙'}];
 await dom.window.NtcuDirectory.fields(d.querySelector('form'),{api,esc:s=>String(s??''),mayWrite:()=>true,ids:[]});
 assert.equal(d.querySelector('[name=instructor]').value,'舊教師');assert.equal(d.querySelector('[name=organizer]').value,'舊單位');
 const picker=d.querySelector('[data-unit-picker]');picker.value='1';picker.dispatchEvent(new dom.window.Event('change',{bubbles:true}));picker.value='2';picker.dispatchEvent(new dom.window.Event('change',{bubbles:true}));
 assert.deepEqual([...d.querySelectorAll('[name=organizationIds]')].map(x=>Number(x.value)),[1,2]);d.querySelector('[data-remove-unit="1"]').click();assert.equal(d.querySelectorAll('[name=organizationIds]').length,1);
 assert.equal(d.querySelector('[name=organizer]').value,'舊單位');assert.equal(d.querySelectorAll('[data-directory-add]').length,2);dom.window.close();
});

test('directory management edits entries and disables writes for readers',async()=>{
 const dom=new JSDOM('<main></main>',{runScripts:'outside-only'}),d=dom.window.document;dom.window.HTMLDialogElement.prototype.showModal=function(){this.open=true;};dom.window.HTMLDialogElement.prototype.close=function(){this.open=false;this.dispatchEvent(new dom.window.Event('close'));};
 dom.window.eval(readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/admin-acorn-ecommerce/js/ntcu-directory.js',import.meta.url),'utf8'));
 let rows=[{id:1,name:'單位甲'}],write=true;const calls=[];const api=async(path,body)=>{if(body){calls.push(body);rows=[{id:1,name:body.name}];return rows[0];}return rows;};const options={api,esc:s=>String(s??''),mayWrite:()=>write};
 await dom.window.NtcuDirectory.management(d.querySelector('main'),'organizations',options);d.querySelector('[data-edit]').click();d.querySelector('dialog input').value='單位乙';d.querySelector('dialog form').dispatchEvent(new dom.window.Event('submit',{bubbles:true,cancelable:true}));await new Promise(r=>setTimeout(r,20));assert.equal(calls[0].name,'單位乙');assert.match(d.querySelector('[data-rows]').textContent,/單位乙/);assert.equal(d.querySelector('dialog'),null);
 write=false;await dom.window.NtcuDirectory.management(d.querySelector('main'),'organizations',options);assert.ok(d.querySelector('[data-add]').disabled);assert.ok(d.querySelector('[data-edit]').disabled);dom.window.close();
});

test('empty teacher defaults to none and tags can be added inline',async()=>{
 const dom=new JSDOM('<form><label><span>講師姓名</span><input name="instructor"></label><label><input name="organizer"></label><label><span>標籤</span><input name="tag"></label></form>',{runScripts:'outside-only'}),d=dom.window.document;
 dom.window.HTMLDialogElement.prototype.showModal=function(){this.open=true;};dom.window.HTMLDialogElement.prototype.close=function(){this.dispatchEvent(new dom.window.Event('close'));};
 dom.window.eval(readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/admin-acorn-ecommerce/js/ntcu-directory.js',import.meta.url),'utf8'));
 const calls=[];const api=async(path,body)=>{calls.push({path,body});return body?{id:5,name:body.name}:[];};
 await dom.window.NtcuDirectory.fields(d.querySelector('form'),{api,esc:s=>String(s??''),mayWrite:()=>true});assert.equal(d.querySelector('[name=instructor]').value,'無');d.querySelector('[data-directory-add=tags]').click();assert.match(d.querySelector('dialog h2').textContent,/標籤/);d.querySelector('dialog input').value='必修';d.querySelector('dialog form').dispatchEvent(new dom.window.Event('submit',{cancelable:true,bubbles:true}));await new Promise(r=>setTimeout(r,20));assert.equal(d.querySelector('[name=tag]').value,'必修');assert.ok(calls.some(x=>x.path.endsWith('/tags')&&x.body?.name==='必修'));dom.window.close();
});
