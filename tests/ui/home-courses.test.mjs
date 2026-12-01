import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
import {JSDOM} from 'jsdom';
const source=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/js/app.js',import.meta.url),'utf8');
const home=source.slice(source.indexOf('function homePage(){'),source.indexOf('// Announcement dates'));
const card=source.slice(source.indexOf('function courseCard('),source.indexOf('\n',source.indexOf('function courseCard(')));
function render(courses){const context=vm.createContext({state:{courses,my:[],announcements:[],user:null},ecSlideIndex:0,escapeHtml:s=>String(s??''),fmtTime:s=>String(s)});vm.runInContext(card+'\n'+home,context);return new JSDOM(vm.runInContext('homePage()',context)).window.document;}
test('homepage shows three latest courses and only recommended tagged courses with cover fallback',()=>{
 const rows=[4,3,2,1].map(id=>({id,name:'Course '+id,tag:id%2===0?'推薦':'',hasCover:id===4}));const d=render(rows);
 const latest=d.querySelector('#latest-courses').nextElementSibling;
 assert.deepEqual([...latest.querySelectorAll('h3')].map(x=>x.textContent),['Course 4','Course 3','Course 2']);
 assert.deepEqual([...d.querySelectorAll('#recommended-courses h3')].map(x=>x.textContent),['Course 4','Course 2']);
 assert.equal(latest.querySelector('img').getAttribute('src'),'api/courses/4/cover');
 assert.equal(latest.querySelectorAll('img')[1].getAttribute('src'),'images/course-default-cover.png');
 assert.equal(d.querySelector('.ec-hero-actions [data-page="login"]'),null);assert.equal(d.querySelector('.ec-hero-actions a[href="#latest-courses"]'),null);
 assert.equal(d.querySelector('.media-capacity-placeholder'),null);assert.equal(d.querySelector('.home-online-status'),null);
});
test('empty homepage explains missing published courses without inventing demo entries',()=>{const d=render([]);assert.equal(d.querySelectorAll('.course-card').length,0);assert.match(d.body.textContent,/目前尚無已上架課程/);assert.match(d.body.textContent,/目前尚無推薦課程/);});

test('long course descriptions collapse to a short expandable summary',()=>{const description='課程簡介與目標'.repeat(50);const d=render([{id:7,name:'課程',description}]);const details=d.querySelector('.course-description');assert.ok(details);assert.equal(details.open,false);assert.equal(details.querySelector('.course-description-short').textContent.length,101);assert.equal(details.querySelector('p').textContent,description);details.open=true;assert.equal(details.open,true);});
test('anonymous users do not get simulated enrollments or progress',async()=>{const fn=source.slice(source.indexOf('async function reloadMy()'),source.indexOf('\n',source.indexOf('async function reloadMy()')));const context=vm.createContext({state:{user:null,my:[{id:7}],demoPreview:true},api:()=>{throw Error('must not load private courses while anonymous')}});vm.runInContext(fn,context);await vm.runInContext('reloadMy()',context);assert.equal(context.state.demoPreview,false);assert.equal(context.state.my.length,0);});

test('recommended courses are limited to three sorted by publication date with ID tie breaker',()=>{const d=render([{id:90,name:'舊課',tag:'推薦',publishDate:'2026-10-01'},{id:2,name:'同日較早',tag:'推薦',publishDate:'2026-11-30'},{id:4,name:'最新',tag:'推薦',publishDate:'2026-12-01'},{id:3,name:'同日較新',tag:'推薦',publishDate:'2026-11-30'},{id:99,name:'非推薦',tag:'',publishDate:'2026-12-02'}]);assert.deepEqual([...d.querySelectorAll('#recommended-courses h3')].map(x=>x.textContent),['最新','同日較新','同日較早']);});
