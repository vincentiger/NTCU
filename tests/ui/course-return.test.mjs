import {test} from 'node:test';import assert from 'node:assert/strict';import {readFileSync} from 'node:fs';import vm from 'node:vm';
const src=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/js/app.js',import.meta.url),'utf8');
test('course action navigation retains course, selected video and position for direct return',()=>{let player=true,opened=null;const c=vm.createContext({state:{page:'home',activeCourse:27},document:{addEventListener(){},getElementById(){return player?{}:null}},coursePlayerVideo:()=>({dataset:{videoId:'7'},currentTime:123}),closeCoursePlayer:()=>{player=false},closeDemoDetail(){},stopWatch(){},$$:()=>[],render(){},window:{scrollTo(){}},requestAnimationFrame(){},openCoursePlayer:id=>{opened=id}});vm.runInContext(src.slice(src.indexOf('let courseReturn=null;'),src.indexOf('function head(')),c);vm.runInContext("nav('exam',{id:27})",c);assert.equal(c.state.page,'exam');vm.runInContext('returnToCourse()',c);assert.equal(opened,27);assert.equal(c.state.page,'home');assert.equal(c.state.playerResume.videoId,7);assert.equal(c.state.playerResume.position,123);});
test('page back restores route parameters and scroll without creating a return loop',()=>{
 const button={hidden:true},list={scrollTop:42};let scroll=0;
 const c=vm.createContext({document:{addEventListener(){},getElementById:id=>id==='siteBackButton'?button:id==='myCourseScroll'?list:null},window:{scrollY:200,scrollTo:(x,y)=>scroll=y},requestAnimationFrame:fn=>fn()});
 const start=src.indexOf('const pageBackStack=[]'),end=src.indexOf('function nav(',start);
 vm.runInContext(src.slice(start,end)+"\nfunction nav(page,params){rememberPage(page,params);}",c);
 vm.runInContext("nav('mine',{page:2});nav('home',{});nav('home',{});",c);
 assert.equal(button.hidden,false);
 vm.runInContext('goPreviousPage()',c);
 assert.equal(vm.runInContext('currentRoute.page',c),'mine');assert.equal(vm.runInContext('currentRoute.params.page',c),2);
 assert.equal(scroll,200);assert.equal(list.scrollTop,42);assert.equal(button.hidden,true);assert.equal(vm.runInContext('pageBackStack.length',c),0);
});
