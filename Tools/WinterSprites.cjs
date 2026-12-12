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
async function draw(){
start(39,51);
disk(19,47,14,3,'s');disk(19,46,12,2,'o');rect(16,33,7,15,'k');rect(17,35,5,12,'t');rect(17,41,2,6,'v');
for(const [top,size] of [[20,18],[13,15],[7,11],[3,7]]){
 for(let y=0;y<size+6;y++){
 let a=Math.min(size,Math.round(y*.98));for(let x=-a;x<=a;x++){
 let end=size+3-Math.round(Math.abs(x)*.21)+Math.round(Math.sin(x*1.3));
 if(y>end)continue;
 let col=(Math.abs(x)==a||y===end)?'k':y>=end-2?'g':x>0?'f':'e';
 if(y<end-2&&Math.abs(x)<a&&y-Math.abs(x)<(2+Math.cos(x)*1.8))col=x>0?'l':'w';
 if(y===end-4 && x%3===0)col='a';dot(19+x,top+y,col)
 }}}
await save('Fir',21);
for(let n=0;n<4;n++){start(39,51);if(n==3)star(19,5);else for(const [x,y] of [[[10,35],[24,27]],[[16,24],[28,36]],[[19,16],[19,39]]][n]){
rect(x,y-3,1,2,'y');disk(x,y,2,2,'k');rect(x-1,y-1,3,3,['p','u','i'][n]);dot(x-1,y-1,'w')}
await save('Toy'+n,21)}
start(39,51);for(let i=0;i<2;i++)for(let x=9+i*-4;x<=29+i*4;x++){let y=21+i*10+Math.round(3*Math.cos((x-19)/6));dot(x,y,'d');if(x%4==0){dot(x,y,'w');dot(x,y+1,x%8?'q':'y')}}await save('Lights',21);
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
start(32,32);disk(16,16,15,15,'p');disk(16,16,13,13,'y');for(let y=0;y<32;y++)for(let x=0;x<32;x++)if((x-16)**2+(y-16)**2<146)data.fill(0,4*(y*32+x),4*(y*32+x+1));line(12,12,20,20,'r');line(12,20,20,12,'r');await save('Warning',15);
start(23,32);for(let y=0;y<31;y++)for(let x=-Math.floor(y/3);x<=Math.floor(y/3);x++)dot(x+11,y,Math.abs(x)===Math.floor(y/3)?'b':x<=0?'w':x<4?'i':'j');await save('Spike',17);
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
const boss=Buffer.from(data);
start(64,64);
rect(0,0,64,64,'b');rect(0,13,64,34,'j');rect(0,29,64,35,'i');
for(let h=0;h<3;h++)for(let x=0;x<64;x++){
 const y=25+Math.round(6*Math.cos(x/9+h*3))+h*9;
 rect(x,y,1,64-y,['l','m','s'][h]);dot(x,y,'c')
}
for(let x of [3,8,56,62]){
 for(let j=0;j<20;j++){let v=Math.floor(j*.33);rect(x-v,32+j+(x%5),2*v+1,1,'g')}
}
for(let i=1;i<40;i++){let x=(i*17+2)%63,y=(i*i*5+5)%47;dot(x,y,'w');if(i%6===0){line(x-1,y,x+1,y,'w');line(x,y-1,x,y+1,'w')}}
for(let y=0;y<64;y++)for(let x=0;x<64;x++){
 const sx=Math.floor((x-32)/1.53+26),sy=Math.floor((y-5)/1.53);
 if(sy<0)continue;
 const i=(sx+55*sy)*4;
 if(boss[i+3])boss.copy(data,4*(x+y*64),i,i+4)
}
star(28,16);
const icon=await sharp(data,{raw:{width:64,height:64,channels:4}}).resize(512,512,{kernel:'nearest'}).removeAlpha().png().toBuffer();
fs.writeFileSync('Assets/UI/ForestGarrison/WinterIcon.png',icon);
}
draw().catch(e=>{console.error(e);process.exitCode=1});
