import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {JSDOM} from 'jsdom';
const source=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/js/online-presence.js',import.meta.url),'utf8');
test('presence shows real counts and each status; missing monitoring stays unknown',async()=>{
 for(const [status,label] of [['normal','頻寬暢通'],['busy','觀看擁擠，請稍候'],['limited','已達觀看人數限制，請稍候'],['unknown','影音服務狀態確認中'],[undefined,'影音服務狀態確認中']]){
 const dom=new JSDOM('<strong id="onlineCount"></strong><strong id="watchingCount"></strong><span id="mediaServiceStatus"><i></i><span></span></span>',{runScripts:'outside-only',pretendToBeVisual:true});
 const w=dom.window;let observer;const OriginalObserver=w.MutationObserver;w.MutationObserver=class extends OriginalObserver{constructor(fn){super(fn);observer=this;}};w.state={csrf:'test'};w.api=async()=>({online:35,watching:12,mediaStatus:status});
 let tick;w.setInterval=fn=>{tick=fn};w.setTimeout=()=>{};w.eval(source);await tick();
 assert.equal(w.document.getElementById('onlineCount').textContent,'35 人');
 assert.equal(w.document.getElementById('watchingCount').textContent,'12 人');
 assert.equal(w.document.getElementById('mediaServiceStatus').textContent,label);await new Promise(resolve=>setImmediate(resolve));observer.disconnect();w.close();
 }
});
