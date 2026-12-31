const assert=require("assert").strict, Module=require("module");
let handler,review,buttons=[],calls=[];
class Modal {
 constructor(app){this.app=app;this.contentEl={createEl(){},empty(){}}}
 open(){review=this;this.onOpen()}
 close(){this.onClose()}
}
class Setting {
 addButton(fn){fn({setButtonText(){return this},onClick(f){buttons.push(f)}});return this}
}
const load=Module._load;
Module._load=(id,...args)=>id==="obsidian"?{Modal,Setting,Notice:class{},Plugin:class{}}:load(id,...args);
const Bridge=require("../raybear-hestia/main.js");
Module._load=load;
const bridge=new Bridge(),root=process.cwd();
bridge.app={vault:{adapter:{getBasePath:()=>root},getName:()=>"Test"},commands:{
 commands:{"jeffnet-publisher:dashboard":{},"obsidian-git:push":{}},
 executeCommandById:id=>calls.push(id)
}};
bridge.registerObsidianProtocolHandler=(name,f)=>{assert.equal(name,"raybear-hestia");handler=f};
bridge.onload();
handler({root:root+"/other",action:"publish"});
handler({root,action:"delete"});
handler({root,action:"sync"});
assert.ok(review);
buttons[0]();
assert.deepEqual(calls,[]);
handler({root,action:"publish"});
assert.deepEqual(calls,["jeffnet-publisher:dashboard"]);
handler({root,action:"sync"});
buttons[3]();
assert.deepEqual(calls,["jeffnet-publisher:dashboard","obsidian-git:push"]);
console.log("Bridge checks passed.");
const fs=require("fs"),path=require("path"),os=require("os");
const temp=fs.mkdtempSync(path.join(os.tmpdir(),"hestia-test-"));
try{
  process.env.LOCALAPPDATA=temp;
  fs.mkdirSync(path.join(temp,"raybear"));
  function checkResponse(op,result){
    const ticket=require("crypto").randomBytes(16).toString("hex");
    handler({root,op,ticket});
    assert.equal(fs.readFileSync(path.join(temp,"raybear","bridge-"+ticket+".reply"),"utf8"),result);
  }
  checkResponse("ping","pong:Git ready · JEFFNET ready");
  checkResponse("sync","ok");
  assert.equal(calls.length,2);
  delete bridge.app.commands.commands["obsidian-git:push"];
  delete bridge.app.commands.commands["jeffnet-publisher:dashboard"];
  checkResponse("sync","git");
  checkResponse("publish","publisher");
  checkResponse("ping","pong:Git unavailable · JEFFNET unavailable");
  assert.equal(calls.length,2);
  console.log("Live response simulation passed.");
}finally{fs.rmSync(temp,{recursive:true,force:true})}
