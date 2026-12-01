import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {JSDOM} from 'jsdom';
const script=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/js/home-hero-video.js',import.meta.url),'utf8');
test('footer opens technology dialog; video ending does not open it',async()=>{
 const dom=new JSDOM('<div><video id="homeHeroVideo"></video><button data-hero-sound>Play</button><a href="information/platform-technology.html" data-platform-technology>技術說明</a></div>',{runScripts:'outside-only',url:'http://localhost:5081/'});
 const w=dom.window,d=w.document,video=d.querySelector('video'),button=d.querySelector('button');
 w.HTMLDialogElement.prototype.showModal=function(){this.open=true;};
 w.HTMLDialogElement.prototype.close=function(){this.open=false;this.dispatchEvent(new w.Event('close'));};
 video.play=async()=>{video.dispatchEvent(new w.Event('play'));};video.pause=()=>{};const link=d.querySelector('a');
 w.eval(script);button.click();await new Promise(resolve=>setTimeout(resolve,0));
 video.dispatchEvent(new w.Event('pause'));assert.equal(d.querySelector('dialog'),null);
 video.dispatchEvent(new w.Event('ended'));assert.equal(d.querySelector('dialog'),null);link.click();const dialog=d.querySelector('dialog');assert.ok(dialog.open);
 assert.equal(dialog.querySelector('iframe').getAttribute('src'),'information/platform-technology.html');
 dialog.querySelector('button').click();assert.equal(dialog.open,false);assert.equal(d.activeElement,link);
 video.parentElement.hidden=true;video.dispatchEvent(new w.Event('ended'));assert.equal(dialog.open,false);
 video.parentElement.hidden=false;video.dispatchEvent(new w.Event('ended'));assert.equal(dialog.open,false);link.click();assert.equal(d.querySelectorAll('dialog').length,1);assert.ok(dialog.open);
 dom.window.close();
});
test('hero does not loop and technology page retains stack without capacity section',()=>{
 const app=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/js/app.js',import.meta.url),'utf8');
 assert.match(app,/id="homeHeroVideo" playsinline/);assert.doesNotMatch(app,/id="homeHeroVideo" loop/);
 const page=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/information/platform-technology.html',import.meta.url),'utf8');
 for(const text of ['.NET 10','SQL Server','MediaHost','Worker','Resend','PBKDF2'])assert.ok(page.includes(text));
 assert.ok(!page.includes('容量目標與目前界線'));
 const html=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/index.html',import.meta.url),'utf8');assert.ok(html.indexOf('data-platform-technology')<html.indexOf('>聯絡我們</a>')); 
});
