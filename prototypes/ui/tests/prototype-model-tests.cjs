const fs=require('fs'),vm=require('vm'),assert=require('assert');
const path=require('path');
const source=fs.readFileSync(path.join(__dirname,'..','StillHere-v7.html'),'utf8');
let script=source.match(/<script>([\s\S]*?)<\/script>/)[1];
script=script.slice(0,script.lastIndexOf('hydrateIcons();renderAll();navigate('));
function element(){
 const children=new Map(),handlers={};
 return {textContent:'',innerHTML:'',checked:false,value:'',style:{},dataset:{},
  classList:{add(){},remove(){},contains(){return false},toggle(){}},
  querySelector(s){if(!children.has(s))children.set(s,element());return children.get(s)},querySelectorAll(){return []},
  setAttribute(){},addEventListener(name,fn){handlers[name]=fn},trigger(name,e={}){handlers[name]?.(e)},focus(){},reportValidity(){return true}}
}
const elems=new Map();
const document={body:element(),querySelector(s){if(!elems.has(s))elems.set(s,element());return elems.get(s)},querySelectorAll:()=>[],addEventListener(){}};
const ctx=vm.createContext({document,window:{addEventListener(){},scrollTo(){}},console,crypto:globalThis.crypto,setTimeout,clearTimeout,Event});
vm.runInContext(script,ctx);
vm.runInContext(`
 renderAll=()=>{};navigate=()=>{};toast=()=>{};
 globalThis.results=[];
 const check=(label,ok)=>results.push({label,ok:!!ok});
 check('Third independent message can share a recipient with the group',state.messages[1].recipients[1].email===state.messages[2].recipients[0].email);
 check('Example has both modes',recipientCount(state.messages[0])===1&&recipientCount(state.messages[1])===2);
 check('Group card label',recipientLabel(state.messages[1])==='Group · 2 recipients');
 check('Group details',recipientDetail(state.messages[1]).includes('Sam Taylor')&&recipientDetail(state.messages[1]).includes('Jamie Ellis'));
 check('Search matches every group member',recipientSearch(state.messages[1]).includes('jamie@example.com'));
 check('Recipient count is distinct across messages',new Set(state.messages.flatMap(m=>recipientsFor(m).map(r=>r.email.toLowerCase()))).size===3);
 check('Duplicates normalised',duplicateRecipient([{name:'A',email:' a@example.com '},{name:'B',email:'A@EXAMPLE.COM'}])===1);
 check('Empty placeholders removed',cleanRecipients([{name:' ',email:''},{name:' B ',email:' b@example.com '}]).length===1);
 const rows=[{name:'One',email:'one@example.com'}];
 const container=$('#test-editor');mountRecipientEditor(container,rows,'test',{acknowledge:true});
 check('One recipient editor',container.innerHTML.includes('Individual recipient')&&container.innerHTML.includes('group-warning" hidden'));
 container.querySelector('[data-recipient-add]').trigger('click');
 check('Add recipient creates group editor',rows.length===2&&container.innerHTML.includes('Shared group email · 2 recipients'));
 rows[1]={name:'Two',email:'two@example.com'};
 check('Group ready requires explicit acknowledgement',!validateRecipientRows(rows,'test',{ready:true,acknowledge:true}));
 $('#test-group-confirm').checked=true;
 check('Acknowledged valid group can be ready',validateRecipientRows(rows,'test',{ready:true,acknowledge:true}));
 check('Incomplete group cannot be marked ready',!validateRecipientRows([{name:'One',email:'one@example.com'},{name:'',email:''}],'test',{ready:true,acknowledge:true}));
 check('Duplicate group cannot be saved',!validateRecipientRows([{name:'One',email:'one@example.com'},{name:'Two',email:'ONE@EXAMPLE.COM'}],'test',{}));
 const rowsFromContacts=[{name:'',email:''}];
 check('Contact selection fills empty initial row',addContactsToRows(rowsFromContacts,[exampleContacts[0]])===1&&rowsFromContacts.length===1&&rowsFromContacts[0].email==='alex@example.com');
 check('Multiple contacts append to same shared message',addContactsToRows(rowsFromContacts,[exampleContacts[1],exampleContacts[2]])===2&&rowsFromContacts.length===3);
 check('An already selected address is not duplicated',addContactsToRows(rowsFromContacts,[{name:'Different name',email:'ALEX@EXAMPLE.COM'}])===0&&rowsFromContacts.length===3);
 const incomplete=[{name:'Unfinished manual recipient',email:''}];
 check('Partial manual entry is not overwritten',addContactsToRows(incomplete,[exampleContacts[3]])===1&&incomplete[0].name==='Unfinished manual recipient'&&incomplete.length===2);
 check('Contact picker uses example addresses only',exampleContacts.every(c=>c.email.endsWith('@example.com')));
 const panel=container.querySelector('[data-contact-panel]');panel.hidden=true;
 const contactOpen=container.querySelector('[data-contact-open]');contactOpen.trigger('click');
 check('Contact picker opens',panel.hidden===false);
 const list=panel.querySelector('[data-contact-list]');check('Contact list displays named sample contacts',list.innerHTML.includes('Alex Morgan')&&list.innerHTML.includes('Jamie Ellis'));
 const search=panel.querySelector('[data-contact-search]');search.value='jamie';search.trigger('input');
 check('Search filters example contacts',list.innerHTML.includes('Jamie Ellis')&&!list.innerHTML.includes('Alex Morgan'));
 panel.querySelector('[data-contact-cancel]').trigger('click');check('Contact picker cancels without adding recipients',panel.hidden===true&&rows.length===2);
 startWizard();for(let i=0;i<wizardSteps.length;i++){wizardStep=i;renderWizard();check('Wizard renders step '+(i+1),$('#wizard-content').innerHTML.length>250)}
 wizardStep=0;renderWizard();wizardNext();check('Welcome advances',wizardStep===1);
 wizardData.warning="14";wizardNext();check('Warning days retained',wizardData.warning===14&&wizardStep===2);
 wizardData.grace="7";wizardNext();check('Grace days retained',wizardStep===3&&wizardData.grace===7);
 wizardData.recipients=[{name:'One',email:'one@example.com'},{name:'Two',email:'two@example.com'}];wizardData.subject='Group draft';wizardNext();check('Group wizard draft',wizardData.messageIncluded&&wizardStep===4);
 wizardNext();check('Review names group',wizardStep===5&&$('#wizard-content').innerHTML.includes('Group draft · group of 2'));
 wizardNext();check('Group draft and settings persisted in memory',!wizardOpen&&state.settings.warning===14&&state.settings.grace===7&&state.messages.length===1&&state.messages[0].status==='draft'&&state.messages[0].recipients.length===2);
 startWizard();wizardData.messageIncluded=false;finishWizard();check('Skip creates no message',state.messages.length===0);
`,ctx);
const failures=ctx.results.filter(r=>!r.ok);assert(!failures.length,JSON.stringify(failures));console.log('Passed '+ctx.results.length+' checks for group recipients and setup flow.');
