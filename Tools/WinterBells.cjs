// Original 16-bar celesta and pizzicato loop in 6/8.
const fs=require('node:fs'),rate=24000, beat=0.25, n=96*rate*beat;
const track=new Float64Array(n);
function note(start,midi,level,decay,bell=false){
 const f=440*2**((midi-69)/12);
 for(let i=0;i<rate*decay*5;i++){
  const t=i/rate,x=2*Math.PI*f*t;
  const tone=Math.sin(x)+.29*Math.sin(2*x)+.12*Math.sin(3*x)+(bell?.14*Math.sin(4.012*x)+.18*Math.sin(2.77*x):0);
  track[(Math.round(start*beat*rate)+i)%n]+=level*Math.min(1,t*120)*Math.exp(-t/decay)*tone;
 }
}
const bass=[50,47,43,45,50,42,43,45,47,45,43,50,40,43,45,50];
const melody=[[78,81,85,86],[83,81,78],[79,83,86,88],[85,81,76],[78,76,74,81],[85,81,78],[79,78,76,83],[81,76,73],[74,78,83,85],[81,76,73],[71,74,79,81],[78,76,74],[76,79,83,86],[88,86,83],[85,83,81,76],[78,74]];
for(let i=0;i<16;i++){
 const a=6*i;
 note(a,bass[i],.14,.36);note(a+3,bass[i]+7,.083,.32);
 for(let j=0;j<4;j++)note(a+[0,2,3,5][j],bass[i]+[12,19,24,19][j],.033,.22);
 melody[i].forEach((m,j)=>{let p=a+[0,2,3,5][j];note(p,m,.105,.36,true);note(p+1.5,m,.018,.32,true)});
}
const b=Buffer.alloc(44+2*n);
b.write('RIFF');b.writeUInt32LE(36+2*n,4);b.write('WAVEfmt ',8);b.writeUInt32LE(16,16);
b.writeUInt16LE(1,20);b.writeUInt16LE(1,22);b.writeUInt32LE(rate,24);b.writeUInt32LE(rate*2,28);
b.writeUInt16LE(2,32);b.writeUInt16LE(16,34);b.write('data',36);b.writeUInt32LE(n*2,40);
track.forEach((v,i)=>b.writeInt16LE(Math.round(32767*Math.tanh(v*1.35)),44+2*i));
fs.writeFileSync('Assets/Resources/WinterBells.wav',b);
