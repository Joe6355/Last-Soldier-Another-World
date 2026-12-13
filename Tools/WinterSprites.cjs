// Original indexed pixel art for the 2027 event. Run from repository root with Node and sharp.
const fs=require('node:fs'),crypto=require('node:crypto'),sharp=require('sharp');
const dir='Assets/Resources/Sorties/';
const palette={k:'18202c',o:'263543',s:'395068',m:'6387a0',l:'99c6d6',c:'c7e6ea',w:'fffbea',i:'55c3dc',j:'3382aa',b:'264d75',g:'193f40',f:'226454',e:'368563',a:'77b27b',h:'563443',t:'935135',v:'d77b36',u:'ffc256',y:'fff19c',r:'932841',p:'d64041',q:'ff8054',x:'633d55',d:'402f34'};
const rgb=Object.fromEntries(Object.entries(palette).map(([k,c])=>[k,Buffer.from(c+'ff','hex')]));
let W,H,data;
function start(w,h){W=w;H=h;data=Buffer.alloc(w*h*4)}
function dot(x,y,c){x=Math.round(x);y=Math.round(y);if(x>=0&&x<W&&y>=0&&y<H&&rgb[c])rgb[c].copy(data,4*(x+y*W))}
function rect(x,y,w,h,c){for(let j=y;j<y+h;j++)for(let i=x;i<x+w;i++)dot(i,j,c)}
function line(x,y,r,b,c){let n=Math.max(Math.abs(r-x),Math.abs(b-y),1);for(let i=0;i<=n;i++)dot(x+(r-x)*i/n,y+(b-y)*i/n,c)}
function disk(x,y,a,b,c){for(let j=-b;j<=b;j++)for(let i=-a;i<=a;i++)if(i*i/(a*a)+j*j/(b*b)<=1.05)dot(x+i,y+j,c)}
function ball(x,y,a,b,shade='l',base='c',light='w'){disk(x,y,a,b,'k');disk(x,y,a-1,b-1,shade);disk(x-1,y-1,a-2,b-2,base);disk(x-Math.floor(a*.28),y-Math.floor(b*.35),Math.max(1,Math.floor(a*.48)),Math.max(1,Math.floor(b*.4)),light)}
function grid(x,y,rows){rows.forEach((s,j)=>[...s].forEach((c,i)=>dot(x+i,y+j,c)))}
function star(x,y){grid(x-5,y-5,['.....k.....','....kuk....','....kyk....','...kywyk...','kkkywwyykkk','kuuyyyuuuuk','.kuyuuuvuk.','..kyuvvuk..','..kuvkvu k.'.replace(' ',''),'.kuk...kuk.','.kk.....kk.'])}
async function save(key,ppu=25){
const file=dir+key+'.png';await sharp(data,{raw:{width:W,height:H,channels:4}}).png().toFile(file);
const meta=fs.readFileSync(dir+'Crystal.png.meta','utf8').replace(/guid: \w+/,'guid: '+crypto.createHash('md5').update('winter2027/'+key).digest('hex')).replace('spritePixelsToUnits: 60','spritePixelsToUnits: '+ppu).replace(/textureCompression: 1/g,'textureCompression: 0').replace('spriteMeshType: 1','spriteMeshType: 0');
fs.writeFileSync(file+'.meta',meta)}
// Two equal lengths tied to the ridge and eaves of the trader's tent.
function tentLights(){
 start(49,26);
 for(let i=0;i<=24;i++){
  const y=1+Math.round(19*i/24+3*Math.sin(Math.PI*i/24));
  for(const x of [24-i,24+i]){
   dot(x,y,'d');
   if(i%6===3){
    rect(x-1,y+1,3,4,'k');
    rect(x,y+2,1,2,['q','y','i','q'][Math.floor(i/6)]);
    dot(x,y+2,'w');
   }
  }
 }
 for(const [x,y] of [[1,20],[24,1],[47,20]])rect(x-1,y-1,3,2,'d');
}
// Contours and snow shelves are authored in half rows around the trunk.
async function tree(){
 const cx=22, canvas=()=>start(45,57);
 canvas();
 disk(cx,52,15,3,'s');disk(cx,51,14,3,'m');disk(cx,50,12,2,'l');
 rect(18,39,9,14,'k');rect(19,40,7,12,'t');rect(20,41,2,10,'v');rect(24,43,2,9,'d');
 for(const [top,outline,shelf,hem] of [
  [27,[1,3,4,5,7,8,9,11,12,13,14,16,16,18,19,21,21],
    [12,12,13,13,12,12,11,10,10,10,11,11,12,11,11,11,12,12,13,14,15,15],
    [21,21,20,20,19,19,18,18,18,19,19,18,18,17,17,16,16,17,17,16,16,16]],
  [17,[1,2,3,4,5,6,6,7,9,10,11,13,13,14,16,17,17],
    [13,13,13,12,12,11,11,10,11,11,12,12,11,11,12,13,14,15],
    [21,21,21,20,20,19,19,18,19,19,18,18,17,17,17,16,16,16]],
  [10,[1,2,2,3,4,4,5,6,6,7,8,10,10,11,13,13],
    [11,11,12,11,10,10,9,10,11,11,11,12,13,14],
    [19,19,18,18,17,17,16,17,17,16,16,16,15,15]],
  [4,[0,1,1,2,3,3,4,4,5,6,7,7,9,9],
    [7,7,7,8,9,8,9,10,11,12],
    [16,16,15,15,14,13,14,14,13,13]]
 ]){
  for(let x=1-hem.length;x<hem.length;x++){
   const a=Math.abs(x),begin=outline.findIndex(n=>n>=a),end=hem[a],s=shelf[a];
   for(let y=begin;y<=end;y++){
    let color=x<0?'e':'f';
    if(y===begin||y===end||y===begin+1&&a===hem.length-1||a>0&&y<outline.findIndex(n=>n>=a+1)-1)color='k';
    else if(y>=end-2)color='g';
    else if(y===s+1)color='b';
    else if(y<=s)color=y===s?'l':x>2&&a<12&&y>begin+2?'c':'w';
    else if(x<-2&&a%5<=1&&y===s+2)color='a';
    dot(cx+x,top+y,color);
   }
  }
 }
 await save('Fir',24);
 for(let n=0;n<4;n++){
  canvas();
  if(n===3)star(cx,5);
  else for(const [x,y] of [[[16,23],[30,35],[11,42]],[[27,22],[16,34],[32,43]],[[22,17],[22,31],[22,45]]][n]){
   rect(x-1,y-3,3,2,'k');dot(x,y-3,'u');
   disk(x,y,3,3,'k');disk(x,y,2,2,['r','v','b'][n]);disk(x,y-1,2,1,['p','u','i'][n]);
   rect(x-1,y-2,2,1,'w');dot(x-1,y-1,'w');
  }
  await save('Toy'+n,24)
 }
 canvas();
 for(const [y0,half] of [[15,5],[25,10],[36,15]]){
  for(let i=-half;i<=half;i++){
   const y=y0+Math.round((1-(i/half)**2)*3);
   dot(cx+i,y,'g');
   if(i%5===0){
    rect(cx+i-1,y,3,3,'k');rect(cx+i,y,1,2,i%2?'u':'q');dot(cx+i,y,'y')
   }
  }
 }
 await save('Lights',24)
}

async function scoutCap(){
 // PlayerAll faces down. The helmet spans x=6..17, y=7..18, below the pack.
 start(22,31);
 grid(5,4,[
 '........kkkkk...',
 '......kkqqpppkk.',
 '....kkqppppprrrk',
 '...kqqppprrrhhkk',
 '..kqqppprrhkk...',
 '..kqpppprpprk...',
 '.kqpppprpppprk..',
 '.kpppprpppprrk..',
 '.kpppppprrrrhk..',
 'kwwkprrrrhhkck..',
 'kwwwkkkkkkwwlk..',
 'kcwwwwwwwwwclk..',
 '.klcccccccclk...',
 '..kkllllllkk....',
 '....kkkkkk......']);
 ball(18,7,3,3,'l','c','w');
 await save('ScoutCap',32);
}
// The danger boundary and the countdown have separate, concentric pivots.
async function spell(){
 start(41,41);
 for(let y=-20;y<=20;y++)for(let x=-20;x<=20;x++){
  const r=Math.hypot(x,y);
  if(r>20.5)continue;
  const a=Math.atan2(y,x);
  let edge=Math.abs(Math.sin(a*4))<.26;
  dot(x+20,y+20,r>19.5?'h':r>18?'p':r>17?'u':r>16.5?'r':edge&&r>14?'v':'r');
  if(r<16.5&&!(edge&&r>14))data[((y+20)*41+x+20)*4+3]=60;
 }
 for(let [x,y] of [[20,3],[37,20],[20,37],[3,20]]){
  disk(x,y,3,3,'h');disk(x,y,2,2,'q');line(x-1,y,x+1,y,'y');line(x,y-1,x,y+1,'y');
 }
 for(let i=0;i<6;i++){
  const a=i*Math.PI/3;
  const ray=(r,t=0)=>[20+Math.cos(a)*r-Math.sin(a)*t,20+Math.sin(a)*r+Math.cos(a)*t];
  line(20,20,...ray(10),'r');
  for(const s of [-1,1])line(...ray(5),...ray(8,3*s),'r');
 }
 disk(20,20,3,3,'p');disk(20,20,1,1,'y');
 await save('Warning',20);
 start(41,41);
 for(let y=-20;y<=20;y++)for(let x=-20;x<=20;x++){
  const r=Math.hypot(x,y);
  if(r>=17.5&&r<=20.3)dot(x+20,y+20,r<18.5?'v':'y');
 }
 await save('FrostSeal',20);
 // Bevelled ice travelling up through cracked ground.
 start(45,49);
 for(let n=0;n<10;n++){
  const a=n*Math.PI/5+.12,tip=n%3===0?21:18;
  const point=(r,z)=>[22+Math.cos(a)*r-Math.sin(a)*z,36+(Math.sin(a)*r+Math.cos(a)*z)*.52];
  line(...point(0,0),...point(13,0),'b');line(...point(13,0),...point(15,2),'b');line(...point(15,2),...point(tip,1),'b');
  line(...point(11,0),...point(16,-3),'j')
 }
 disk(22,36,16,5,'b');disk(22,35,16,4,'j');disk(22,35,14,3,'i');
 function shard(x,y,h,w,bend){
  for(let i=0;i<=h;i++){
   const t=i/h,cx=x+Math.round(bend*(1-t)),r=Math.round(w*(t<.39?t/.39:t<.82?1:(1-t)/.18));
   for(let dx=-r;dx<=r;dx++){
    let col=Math.abs(dx)===r?'b':dx<-.5*r?'w':dx<0?'c':dx>r*.5?'j':'i';
    if(dx===0&&r>0)col='w';
    if(i>h*.55&&i+dx>h*.82&&Math.abs(dx)<r)col=dx<0?'i':'j';
    if(i+Math.abs(dx)<h*.34&&Math.abs(dx)<r)col=dx<0?'w':'c';
    dot(cx+dx,y-h+i,col)
   }
  }
 }
 shard(16,36,21,5,-11);shard(29,36,26,5,9);shard(22,39,36,7,-2);
 shard(13,39,12,4,-5);shard(30,40,15,4,5);
 for(const [x,y] of [[11,10],[34,8],[41,26],[4,24],[25,42],[17,39]]){
  line(x-1,y,x+1,y,'w');line(x,y-2,x,y+2,'w');dot(x+1,y+1,'i');
 }
 await save('Spike',22);
 start(43,43);
 for(let i=0;i<12;i++){
  const a=i*Math.PI/6+.19,d=[18,13,16,19,12][i%5];
  const x=Math.round(21+Math.cos(a)*d),y=Math.round(21+Math.sin(a)*d);
  if(i%3===0){line(x-2,y,x+2,y,'w');line(x,y-2,x,y+2,'w')}
  else grid(x-1,y-2,i%2?['.b.','bcb','wib','.jb','.b.']:['.j.','jw.','ib.','.b.']);
 }
 await save('IceBurst',20);
}
async function draw(){
await tree();await scoutCap();
tentLights();await save('Garland');
start(23,22);disk(11,19,10,2,'s');grid(1,0,[
'.....kkk.....kkk.....','....kuyukkkkkuuyk....','....kuktyyyytukuk....','....kvuukyykuuuvk....','..kkktvvkuukvvvtkkk..','.kqqqqqqqyuqqqqqqqpk.','kqqpppppuyyupppppprrk','kpppppppuyyupppprrrrk','kpppppppuyyupppprrrrk','kkkkkkkkuttukkkkkkkkk','.krpppppuyyuppprrrrk.','.kprppppuyyuppprrrrk.','.kppppppuyyuppprrrrk.','.kppppppuyyuppprrrrk.','.kppppppuyyuppprrrrk.','.kprrpppuyyuprrrrrrk.','.krrrrrruyuurrrrrrrk.','.khrrrrrvuuvrrrrhhhk.','.kkkkkkkkkkkkkkkkkkk.']);await save('Present',27);
start(27,22);disk(13,19,13,2,'s');rect(1,5,25,14,'k');rect(2,3,23,4,'k');rect(3,4,21,5,'l');rect(2,6,23,4,'p');rect(3,11,21,7,'r');rect(3,12,21,1,'p');for(let x of [4,20]){rect(x,4,3,14,'t');rect(x,5,2,12,'u');dot(x,13,'w')}rect(3,4,21,1,'w');rect(11,8,6,6,'k');rect(12,9,4,4,'u');rect(13,10,2,2,'d');dot(12,9,'w');rect(2,3,8,3,'w');rect(16,3,7,3,'w');rect(8,3,2,5,'c');await save('WinterChest',26);
start(19,14);grid(0,0,['......kkkkkk.......','....kkqqppprkk.....','...kqqpppppprrkk...','..kqppppppprrrprk..','..kpppppprrrrkkpk..','.kqppppprrrrk.kkrk.','.kpppprrrrrrk.kccck','.krrrkkkkkkkrkcwwck','kkkkkwwwwccckkcwclk','kwwwwwwwwcccclkllk.','kwwwwwccccclllkkk..','kccclllllllllmk....','.kkkkkkkkkkkkk.....']);await save('Cap');
start(19,14);grid(0,0,['.........k.........','........kyk........','..k....kywyk....k..','.kwk..kiiyjik..kwk.','.kcikkiiiyjjikkick.','..kliiibbybbjjjlk..','..kliibbyyybbjjlk..','..kccibbywybbjcck..','..kyyyyyyyyyyyyuk..','..kuuuvuuuuuvuuuk..','..kbbbbiijiibbbbk..','...kkkkkkkkkkkkk...']);await save('Crown');
start(15,18);rect(6,0,3,5,'k');rect(5,2,5,4,'u');ball(7,10,7,7,'r','p','q');line(2,10,12,10,'u');dot(5,7,'w');await save('Bauble');
start(21,21);for(let x=0;x<8;x++){let t=x*Math.PI/4;for(let i=1;i<=9;i++){let u=10+Math.cos(t)*i,v=10+Math.sin(t)*i;disk(Math.round(u),Math.round(v),1,1,'b')}}for(let x=0;x<8;x++){let t=x*Math.PI/4;line(10,10,10+Math.cos(t)*9,10+Math.sin(t)*9,'c')}disk(10,10,4,4,'j');disk(10,10,3,3,'i');rect(9,9,3,3,'w');await save('Flake');
start(3,3);rect(0,0,3,3,'w');await save('Snow');
start(27,30);rect(5,0,17,11,'k');rect(6,1,15,9,'r');rect(10,1,7,10,'i');rect(12,1,3,10,'w');ball(13,17,12,12,'t','u','y');disk(13,17,9,9,'b');disk(13,17,8,8,'j');star(13,17);await save('Medal');
start(25,27);disk(12,23,11,3,'s');for(const [x,y,h,r] of [[6,12,11,4],[19,9,14,4],[12,0,24,6]]){
 for(let j=0;j<h;j++){let w=Math.min(r,j,Math.floor((h-j)*.69));for(let a=-w;a<=w;a++)dot(x+a,y+j,Math.abs(a)==w?'k':j<r?'c':a<0?'i':a==0?'w':a<w-1?'j':'b')}
 line(x,y+1,x-2,y+r,'w')}
await save('Ice',27);
await spell();
start(20,25);ball(10,17,8,7);ball(10,8,7,7);rect(4,12,13,3,'r');rect(4,12,9,1,'p');rect(6,6,2,3,'k');rect(12,6,2,3,'k');line(9,9,6,10,'v');dot(10,18,'k');await save('Snowling',22);
start(55,59);disk(27,54,22,4,'s');ball(27,41,19,15,'m','l','c');ball(27,35,16,13);for(const d of [-1,1]){
 let x=27+d*20;ball(x,37,7,8,'b','j','i');rect(x-5,33,11,4,'g');rect(x-4,33,8,1,'a');
 for(let i=0;i<3;i++){rect(x-5+i*4,38,3,6,'b');rect(x-5+i*4,38,2,4,'i')}
}
for(let y of [35,41,47])ball(25,y,3,3,'k','o','s');
rect(12,22,30,10,'k');rect(13,24,28,7,'r');rect(14,24,19,4,'p');rect(34,28,7,14,'k');rect(35,29,5,12,'p');rect(35,36,5,2,'u');
ball(26,17,15,12);rect(11,3,30,10,'k');rect(12,4,28,8,'b');rect(14,4,20,7,'j');rect(7,10,38,4,'k');rect(8,11,36,2,'i');rect(16,1,21,4,'k');rect(17,2,19,2,'m');rect(14,7,25,2,'r');rect(21,6,5,4,'u');
for(let i=0;i<2;i++){let x=15+i*13;rect(x,16,6,5,'k');rect(x+1,17,3,2,'u');for(let j=0;j<3;j++)line(x-1,14+i*3+j,x+6,17-i*3+j,'k')}
for(let i=0;i<10;i++)rect(22-i,20+Math.floor(i/4),2,Math.max(1,4-Math.floor(i/3)),i<5?'v':'u');
for(let x=22;x<34;x+=3)rect(x,24-(x-22)**2/55,2,2,'o');
dot(17,5,'w');rect(12,12,8,1,'w');await save('Giant',16);
// Raised fists and cold light during the locked warning.
for(const side of [-1,1]){
 const x=27+side*20;
 for(let y=27;y<47;y++)for(let j=x-7;j<=x+7;j++)if(Math.abs(j-27)>17)data.fill(0,4*(j+y*W),4*(j+y*W+1));
 disk(x-side*3,32,5,6,'k');disk(x-side*3,32,4,5,'m');
 ball(x,25,7,9,'b','j','i');
 rect(x-5,28,11,4,'g');rect(x-4,28,8,1,'a');
 for(let i=0;i<3;i++){rect(x-5+i*4,19,3,7,'i');rect(x-5+i*4,19,2,5,'c');rect(x-5+i*4,18,2,2,'w')}
 line(x-2,14,x+2,14,'w');line(x,11,x,17,'w');
}
for(let x of [16,29]){rect(x,17,4,3,'i');rect(x+1,17,2,2,'w')}
await save('GiantCast',16);
}
draw().catch(e=>{console.error(e);process.exitCode=1});
