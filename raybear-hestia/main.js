const {Plugin, Modal, Notice, Setting} = require("obsidian");
const path = require("path");
const fs = require("fs");
const GIT="obsidian-git:push", PUBLISHER="jeffnet-publisher:dashboard";

function reply(ticket, value) {
  if (!/^[a-f0-9]{32}$/.test(ticket || "") || typeof ticket!=="string" || !process.env.LOCALAPPDATA) return;
  const file=path.join(process.env.LOCALAPPDATA,"raybear","bridge-"+ticket+".reply");
  try { fs.writeFileSync(file,value,{flag:"wx"}); }
  catch { new Notice("Raybear could not receive the connection status."); }
}
function available(app,id) { return !!app.commands?.commands?.[id]; }
function run(app,id) {
  try {
    if(available(app,id) && app.commands.executeCommandById(id))return true;
  }catch{}
  new Notice("Command unavailable. Check the required plugin in this vault.");
  return false;
}
class Review extends Modal {
  onOpen() {
    this.contentEl.createEl("h2", {text:"Commit and sync " + this.app.vault.getName() + "?"});
    this.contentEl.createEl("p", {text:"Continue only if you initiated this in Raybear. Git can push all vault changes and new files allowed by your Git settings."});
    new Setting(this.contentEl)
      .addButton(b=>b.setButtonText("Cancel").onClick(()=>this.close()))
      .addButton(b=>b.setButtonText("Commit and sync").onClick(()=>{
        this.close();
        run(this.app,GIT);
      }));
  }
  onClose() {this.contentEl.empty();}
}
module.exports = class Hestia extends Plugin {
  onload() {
    this.registerObsidianProtocolHandler("raybear-hestia", p=>{
      const local=this.app.vault.adapter.getBasePath?.();
      if(!local || typeof p.root!=="string" || !path.isAbsolute(p.root) ||
         path.relative(local,p.root)!=="")return new Notice("Raybear vault mismatch. Check the selected folder.");
      const git=available(this.app,GIT), publisher=available(this.app,PUBLISHER);
      if((p.op || p.action)==="ping"){
        const status="Git "+(git?"ready":"unavailable")+" · JEFFNET "+(publisher?"ready":"unavailable");
        new Notice("Raybear connected to "+this.app.vault.getName()+"\n"+status,8000);
        reply(p.ticket,"pong:"+status);
      }else if((p.op || p.action)==="publish"){
        reply(p.ticket,run(this.app,PUBLISHER)?"ok":"publisher");
      }else if((p.op || p.action)==="sync"){
        if(!git){new Notice("Enable the Git plugin in this vault.");reply(p.ticket,"git");return;}
        new Review(this.app).open();
        reply(p.ticket,"ok");
      }
    });
  }
};
