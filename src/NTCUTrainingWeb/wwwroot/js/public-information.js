// Native links work without JavaScript; enhance the return-to-top focus target.
document.addEventListener('click',event=>{
 const link=event.target.closest('[data-back-to-top]');
 if(!link)return;
 const target=document.getElementById('page-top');
 if(!target)return;
 event.preventDefault();
 window.scrollTo({top:0,behavior:'instant'});
 target.focus({preventScroll:true});
});
