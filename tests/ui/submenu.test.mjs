import{JSDOM}from'jsdom';import{readFileSync}from'node:fs';import{test}from'node:test';import assert from'node:assert/strict';
test('hover survives Acorn menu replacement and stays open over children',()=>{
 const html='<li class="ntcu-other-group"><button id="ntcu-other-toggle" aria-expanded="false">其他管理</button><ul id="ntcu-other-menu" hidden><li><a href="#tags">標籤管理</a></li></ul></li>';
 const dom=new JSDOM('<ul id="menu">'+html+'</ul>',{runScripts:'outside-only'}),d=dom.window.document;
 const source=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/admin-acorn-ecommerce/js/ntcu-pipeline.js',import.meta.url),'utf8');dom.window.eval('let session={user:{id:1}};'+source.slice(source.indexOf('function showOtherMenu('),source.indexOf('const states=')));
 d.querySelector('#menu').innerHTML=html;
 const toggle=d.querySelector('button'),menu=d.querySelector('#ntcu-other-menu'),child=menu.querySelector('a');
 toggle.dispatchEvent(new dom.window.MouseEvent('mouseover',{bubbles:true,relatedTarget:d.body}));assert.equal(menu.hidden,false);assert.equal(toggle.getAttribute('aria-expanded'),'true');
 toggle.dispatchEvent(new dom.window.MouseEvent('mouseout',{bubbles:true,relatedTarget:child}));assert.equal(menu.hidden,false);
 child.dispatchEvent(new dom.window.MouseEvent('mouseout',{bubbles:true,relatedTarget:d.body}));assert.equal(menu.hidden,true);dom.window.close();
});
