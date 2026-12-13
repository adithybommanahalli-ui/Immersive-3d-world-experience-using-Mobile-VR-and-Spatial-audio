import fs from 'node:fs';
import {Presentation,PresentationFile} from '@oai/artifact-tool';
import {resolvePresentationFont,makeSpeakerNotesParagraphs} from 'file:///C:/Users/adith/.codex/plugins/cache/openai-primary-runtime/presentations/26.1210.11222/skills/presentations/container_tools/artifact_tool_utils.mjs';
import {defineLayoutSlot,fillLayoutSlot} from 'file:///C:/Users/adith/.codex/plugins/cache/openai-primary-runtime/presentations/26.1210.11222/skills/presentations/container_tools/native_layout_slots.mjs';
const font=resolvePresentationFont({fontFamily:'Arial'}),fontPolicy={basis:'design',families:[font]};
const p=Presentation.create({slideSize:{width:1280,height:720}}), m=p.masters.add('Virtual Explorer');
const night='#101D2B',white='#FAF8F0',sun='#FFB852',blue='#03665E',pale='#D3DFE6',ink='#243A46';
const pos=(left,top,width,height)=>({left,top,width,height}),style=(n,color,bold=false)=>({typeface:font,fontFamily:font,fontSize:n+'pt',color,bold,insets:0,verticalAlignment:'middle',alignment:'left',wrap:'square',autoFit:'none'});
let s,fg,ac,body,src,layouts={};
const slides=[];
function page(title,dark=true,cover=false){
fg=dark?white:night;body=dark?pale:ink;ac=dark?sun:blue;src=[];
let k=cover?'Opening':dark?'Night':'Day';
if(!layouts[k]){
 const l=p.layouts.add(k);l.setParentLayoutId(m.id);
 const slot=defineLayoutSlot(l,{name:'Title',type:'title',index:0,position:cover?pos(58,164,525,263):pos(60,43,1156,74),style:style(cover?53:36,fg,true)});
 layouts[k]=[l,slot];
}
let [l,t]=layouts[k];s=p.slides.add({layoutId:l.id});s.background.fill=dark?night:white;slides.push(s);fillLayoutSlot(s,t,title);
}
function txt(name,t,x,y,w,h,n,c=body,b=false){let q=s.shapes.add({name,geometry:'textbox',position:pos(x,y,w,h),fill:'none',line:{fill:'none',style:'solid',width:0}});q.text=t;q.text.style=style(n,c,b);return q}
function img(id,x,y,w,h){
const dir='C:/Users/adith/Documents/Codex/2026-12-11/d-unity-arvr/work/camera-candidates/',name=fs.readdirSync(dir).find(f=>f.startsWith(id+(id==='MedievalFortress'?'_02':'_'))),data=fs.readFileSync(dir+name);
let q=s.images.add({blob:data.buffer.slice(data.byteOffset,data.byteOffset+data.length),contentType:'image/jpeg',fit:'cover',alt:id+' model render',position:pos(x,y,w,h)});q.name='Scene '+id;if(id==='NewYorkHighway')q.crop={left:.26,top:.499,right:.481,bottom:0};
src.push('World render from the Unity project, '+id+'.');}
function link(to,label,x,y,w){txt('jump-'+to,label,x,y,w,38,14,ac,true)}
function end(cue,source,extra){
let i=slides.length;
if(i>2)link(2,'Overview',60,650,115);
if(extra)link(extra[0],extra[1],202,650,355);
s.speakerNotes.text=makeSpeakerNotesParagraphs({cues:cue,sources:[source,...src]});}
function pair(y,head,copy,w=575,x=60){txt('Panel heading',head,x,y,w,41,23,fg,true);txt('Detail',copy,x,y+48,w,92,18,body)}
const trace='Modern City tracking trace.csv, frame_ms and realtime_s. Tracking validation.md, Validation status.';
const xr='Assets/Scripts/Core/XRModeManager.cs and Assets/Scripts/VR/ARCore6DoFTracker.cs.';
page('ARVR Virtual\nExplorer',true,true);
img('MomoyamaCastle',594,0,686,720);
txt('Subtitle','Exploring seven 3D worlds on an Android phone',60,432,475,88,22);
link(2,'Start the tour',60,614,220);
end(['Imagine stopping at the castle gate and putting on a VR viewer. What should you see first? The project starts with that question.'],'ARVR Unity project, ProjectSettings/EditorBuildSettings.asset.');
page('Project overview',false);
img('ModularCity',673,0,607,720);
txt('Lead','Where would you stand to get the best view?',60,161,565,126,32,fg,true);
txt('Description','Choose a world and use touch controls to find a viewpoint. Tap VR Mode to look around from that exact spot.',60,316,554,135,20);
txt('Example','Try it on a city street, beside a racetrack or on the banks of the river in Rome.',60,462,554,98,18);
link(3,'Implementation',60,629,160);link(4,'Phone test',248,629,132);link(7,'System flow',407,629,155);
end(['Ask the audience to pick a location. Explain how they could frame a view on the phone before putting it into a viewer.','Use the links at the bottom to jump to a section, or advance normally to follow the full presentation.'],'Assets/Scripts/UI/MainMenuController.cs and Assets/Scripts/Controls/ExplorationHUDBuilder.cs.');
page('Implementation');
txt('Lead','Unity saves the camera’s position and direction when the player taps VR Mode.',60,147,1115,118,29,fg,true);
for(const [x,name,desc] of [[60,'3DoF','The phone senses head turns. You can look around while staying in one place.'],[665,'6DoF','On compatible phones, ARCore also tracks physical movement. Leaning forward moves the viewpoint closer.']]){
 txt('Mode',name,x,295,530,98,51,ac,true);txt('Mode detail',desc,x,405,533,145,19);}
txt('Stereo','Unity renders a separate view for each eye in both modes.',60,569,1120,54,18,fg,true);
end(['DoF means degrees of freedom. Demonstrate a head turn first, then lean forward to explain the extra movement that positional tracking adds.','The app requests camera access for 6DoF. The 3DoF path uses orientation alone.'],xr+' Assets/Scripts/VR/CardboardStereoRig.cs.',[7,'See the system flow']);
page('Performance evaluation');
img('ModernCity',728,0,552,720);
txt('Test','Modern City on an RMX3844 running Android 16',60,146,646,52,18);
txt('Measurement','29.99 FPS',52,214,665,149,79,ac,true);
txt('Meaning','The earlier build averaged 33.35 ms per frame over a 36.73-second recording.',60,382,624,108,21,fg,true);
txt('Scope','This test covers one phone and one world. The delay between a head movement and the display update remains unknown.',60,511,624,116,17);
end(['The recording contains 1,103 complete frames. Dividing 1,000 by the mean frame time gives 29.99 frames per second.','The phone ran the earlier tracking build. The revised visuals and audio still need their own performance run.'],trace,[9,'Tracking interruptions']);
page('Testing',false);
txt('Lead','What happens when the player switches to VR?',60,135,1150,76,27,fg,true);
function row(y,label,desc){txt('Test name',label,60,y,345,84,21,ac,true);txt('Test description',desc,420,y,790,94,18,body)}
row(235,'Project checks','Unity imported the project and compiled the C# scripts. All seven scenes passed the camera and tracking setup checks.');
row(366,'Phone test','An earlier Android build recorded 1,098 distinct tracking samples in Modern City.');
row(497,'Next device test','Face a landmark and enter each mode. Check that the view stays aligned, then move 30 cm and measure the return error in 6DoF.');
end(['Use a landmark near the middle of the screen to make a shift in viewpoint easy to spot.','For the distance trial, mark the starting point, move the phone along one axis and return to the mark. Repeat in every world.'],'Logs/WorldImport.log, check_tracking.py and Tracking validation.md, Device test procedure and Validation status.',[4,'Review the phone test']);
page('Results and outcomes');
img('RomeRiverside',0,134,1280,255);
for(const [x,value,desc] of [[60,'7 worlds','Each world has a 2560 × 1440 preview in the menu.'],[460,'8 minutes','Day and night last four minutes each. Stars and a moon appear after sunset.'],[860,'34 sounds','Sound sources stay in the scene as the player turns in either viewing mode.']]){
 txt('Result',value,x,416,378,82,36,ac,true);txt('Result detail',desc,x,494,362,126,17);}
end(['These are features in the updated project. A phone test still needs to confirm how the new sky looks and how the sound changes as the listener turns.','In Modern City, the helicopter and the traffic occupy different positions. Headphones make that a useful demonstration.'],'Assets/Resources/EnvironmentPreviews, AudioProfiles and NightSky.shader. Assets/Scripts/Environment/DayNightCycleController.cs.',[10,'Next steps']);
page('System flow',false);
for(const [i,h,d] of [[1,'Choose a world','Select a preview to load the 3D scene.'],[2,'Find a viewpoint','Move with the joystick or drag to adjust the view.'],[3,'Tap VR Mode','The app pauses touch controls and saves the camera view.'],[4,'Choose tracking','3DoF follows head turns. On supported phones, 6DoF also follows changes in position.'],[5,'Exit VR','The app restores the single camera and touch controls.']]){
 let y=139+(i-1)*96;
 txt('Stage '+i,'0'+i,60,y,94,80,29,ac,true);txt('Action '+i,h,169,y,328,80,21,fg,true);txt('Response '+i,d,505,y,691,80,17);
}
end(['Advance one step at a time. Pause after the third step and ask what should happen if the player turns the phone while choosing a mode.','The app takes the starting view from the instant the player taps VR Mode.'],xr+' Assets/Scripts/Controls/ControlSchemeManager.cs.',[3,'Compare 3DoF and 6DoF']);
page('How the app differs');
img('MedievalFortress',673,0,607,720);
txt('Lead','Can you walk around the tower before entering VR?',60,156,568,151,28,fg,true);
pair(316,'Fixed 360° viewers','You can look in any direction from the spot where the camera captured the image.',550);
pair(475,'ARVR Virtual Explorer','You can walk around the 3D model, choose a side of the tower and start VR from there.',550);
end(['Use the tower as a concrete example. A panorama shows one capture point. In the 3D scene the player can choose a new viewpoint with touch controls before turning on VR.','This comparison is specific to fixed panoramas. Other 3D apps may also support free movement.'],'Unity project, Assets/Scripts/Controls/ExplorationHUDBuilder.cs and Assets/Scripts/Core/XRModeManager.cs.',[7,'View the sequence']);
page('Challenges and limitations');
txt('Lead','6DoF needs a compatible phone and enough visual detail for the camera to track movement.',60,150,1130,128,28,fg,true);
txt('Count','2',49,287,180,234,139,ac,true);
txt('Measure','tracking interruptions',60,531,448,59,24,ac,true);
txt('Detail','During the Modern City test, ARCore reported too few visual features to keep tracking.',536,322,650,111,20);
txt('Fallback','Players can choose 3DoF when positional tracking is unavailable. They can still look around from a fixed spot.',536,459,650,143,20);
end(['The two interruptions occurred during a single short recording. That count cannot predict how often other phones will lose tracking.','The prototype warns players about compatibility. It still needs tests of drift and recovery after the camera loses sight of its surroundings.'],trace+' The trace records InsufficientFeatures. '+xr,[4,'Review performance']);
page('Future enhancements',false);
img('RacingTrack',738,0,542,720);
pair(145,'Check compatibility before VR','Offer 3DoF first when the phone cannot support positional tracking.',630);
pair(311,'Measure drift and recovery','Repeat the same 30 cm movement in every world. Record how far the view shifts after tracking resumes.',630);
pair(481,'Improve frame rate','Compare frame times across phones. Reduce detail in distant objects where rendering slows down.',630);
end(['Start with a short list of phone models and repeat the same route in each world. Measure the impact of each rendering change before keeping it.','Try a tracking interruption while the phone is stationary, then repeat while moving it.'],'Proposed work based on Tracking validation.md, Device test procedure and Validation status.',[5,'Return to testing']);
page('Conclusion');
img('NewYorkHighway',618,0,662,720);
txt('Closing thought','Players choose where to stand before they put on the viewer.',60,168,512,244,33,fg,true);
txt('Closing detail','3DoF lets them look around from that spot. Reliable movement in 6DoF still needs testing across more phones and worlds.',60,441,502,160,19);
end(['Return to the opening question. In this design, the castle gate should still be in front of you when the viewer goes on.','Invite questions about the tracking modes or the phone recording. Use the links to revisit the relevant slide.'],xr+' Tracking validation.md, Validation status.',[4,'Phone test']);
fs.mkdirSync('work/renders',{recursive:true});
await (await PresentationFile.exportPptx(p)).save('work/base.pptx');
for(let i=0;i<slides.length;i++){
 global.gc();let r=await p.export({slide:slides[i],format:'png',scale:1});fs.writeFileSync('work/renders/'+(i+1)+'.png',new Uint8Array(await r.arrayBuffer()));}



