#define INDOOR
#define RAYS 2.6
#define FOG 1.5
#define SKYC mix(mix(vec3(.75,.8,.78),vec3(1.1,.55,.25),D),vec3(.06,.09,.14),K)
#define AMB mix(mix(vec3(.075,.084,.082),vec3(.085,.06,.043),D),vec3(.007,.011,.017),K)
#define SUNDIR vec3(-.8,.62,.12)
#define SUNI 5.
#define GLOW mix(2.5,4.,K)
#define RO vec3(3.2,1.8,-2.)
#define LOOK vec3(-.24,.13,1.)
#define FOC .95
#define NL 3
#define LM 1.5
#define WET 1.1
vec3 lp(int i){return vec3(1.5,6.7,14.+float(i)*13.);} vec3 lc(int i){return vec3(1.,.62,.3)*mix(.3,1.,max(K,D))*(i==1?.35:1.);}
float rough(vec2 p){return smoothstep(3.5,7.,abs(p.x-1.))*.7;}
float gh(vec2 p){return (f2(p*1.6)-.5)*.05+smoothstep(.62,.8,f2(p*.5+9.))*.25*rough(p);}
vec2 scene(vec3 p){vec2 r=vec2(1e3,0);vec3 q;
  float w=-(p.x+15.);w=p.x+15.;float wl=max(-w-.0,w-1e3);float d=abs(p.x+15.4)-.4;float o=max(abs(mod(p.z,7.)-3.5)-2.4,abs(p.y-8.3)-2.7);float bars=min(abs(mod(p.z,.96)-.48)-.035,abs(mod(p.y,.9)-.45)-.035);d=max(d,-max(o,-1.));d=min(d,max(max(o,bars),abs(p.x+15.4)-.05));vec2 id=vec2(floor(p.z/.96),floor(p.y/.9));r=mn(r,d,2.);if(h2(id)>.42&&h2(id+3.)>.5)r=mn(r,max(o,abs(p.x+15.4)-.02),4.);
  r=mn(r,17.-p.x,2.);r=mn(r,62.-p.z,2.);r=mn(r,p.z+6.,2.);r=mn(r,13.6-p.y,4.);
  q=vec3(p.x-1.,p.y,mod(p.z,7.)-3.5);float t=min(bx(q-vec3(0,11.2,0),vec3(17.,.14,.14)),bx(q-vec3(0,13.2,0),vec3(17.,.12,.12)));float k=mod(q.x,2.4)-1.2;t=min(t,max(abs(abs(k)*1.7+q.y-13.2)*.5-.06,max(abs(q.z)-.07,abs(q.y-12.2)-1.)));r=mn(r,t,4.);
  q=vec3(abs(p.x-1.)-8.6,p.y,mod(p.z,7.)-3.5);r=mn(r,min(bx(q-vec3(0,5.6,0),vec3(.32,5.6,.09)),min(bx(vec3(abs(q.x)-.3,q.y-5.6,q.z),vec3(.05,5.6,.3)),bx(q-vec3(0,.3,0),vec3(.6,.3,.6)))),4.);
  if(p.x>8.){q=p-vec3(12.6,0,0);q.z=mod(p.z,9.)-4.5;float c=cyl(q-vec3(0,3.4,0),2.3,3.4)-.05;c=min(c,max(abs(length(q.xz)-2.36)-.05,abs(mod(q.y,1.7)-.85)-.08)+max(q.y-6.8,0.));c=min(c,cap(q,vec3(0,6.6,0),vec3(0,13.,0),.28));c=min(c,cap(vec3(q.xy,p.z),vec3(-2.9,7.7,-5.),vec3(-2.9,7.7,60.),.24));r=mn(r,c,7.);}else r=mn(r,max(8.2-p.x,.3)+.3,7.);
  {vec3 a=p-vec3(-13.2,3.6,30.);float c=bx(a,vec3(1.6,.08,28.));c=min(c,max(min(abs(a.y-1.05)-.03,abs(mod(a.z,1.6)-.8)-.03),max(abs(a.x-1.55)-.03,max(abs(a.z)-28.,abs(a.y-.55)-.52))));r=mn(r,c,4.);vec3 s=p-vec3(-10.9,-1.3,17.);float st=max(abs(s.x)-.6,max(abs(s.y-2.45)-2.45,abs((s.y-s.z*.86)*.76)-.08));float h=max(max(abs(s.x)-.6,abs(mod(s.y,.3)-.15)-.03),max(abs((s.y-s.z*.86)*.76)-.18,abs(s.y-2.45)-2.45));h=min(h,max(abs(abs(s.x)-.6)-.03,max(abs((s.y-.9-s.z*.86)*.76)-.04,abs(s.y-3.)-2.9)));r=mn(r,min(h,st+.12),4.);}
  for(int i=Z;i<3;i++){vec3 a=p-vec3(1.5,6.9,14.+float(i)*13.);float c=cap(a,vec3(0),vec3(0,6.,0),.03);c=min(c,max(abs(length(a.xz)-mix(.75,.16,clamp((a.y+.3)/.55,0.,1.)))-.03,abs(a.y)-.28));r=mn(r,c,4.);r=mn(r,length(a+vec3(0,.12,0))-.16,15.);}
  for(int i=Z;i<7;i++){float f=float(i);vec3 c=vec3(i<4?-4.5-h1(f)*2.5:5.2+h1(f)*2.,.5,10.+f*4.1);q=p-c;q.xz=rot(h1(f+3.)*1.4)*q.xz;float s=.5+h1(f+5.)*.35;float e=bx(q-vec3(0,s-.5,0),vec3(s*1.3,s,s))-.02;e=max(e,-(max(abs(mod(q.y,.34)-.17)-.012,-(e+.05))));r=mn(r,e,19.);}
  q=p-vec3(-2.7,0,24.);r=mn(r,min(cyl(q-vec3(0,.45,0),.3,.45),cyl(q-vec3(.7,.45,.35),.3,.45)),5.);q=p-vec3(4.6,.3,12.);r=mn(r,cyl(q.yxz,.3,.45),6.);
  return r;}
