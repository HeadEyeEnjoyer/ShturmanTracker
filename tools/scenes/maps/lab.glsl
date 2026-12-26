#define INDOOR
#define NOSUN
#define FOG 1.1
#define AMB mix(vec3(.034,.04,.04),vec3(.005,.004,.005),K)
#define LAMP mix(vec3(1.7,2.,1.95),vec3(.01),K)
#define GLOW mix(.35,2.,K)
#define RO vec3(-.2,1.6,0)
#define LOOK vec3(.012,-.01,1.)
#define FOC .82
#define NL 4
vec3 lp(int i){float f=float(i);return K<.5?vec3(0,2.75,5.+f*7.5):i==0?vec3(-1.75,2.5,8.):i==1?vec3(1.75,2.5,20.):i==2?vec3(-1.75,2.5,32.):vec3(0,1.5,43.);}
vec3 lc(int i){return K<.5?vec3(.62,.75,.74)*(i==1?.12:.2):vec3(1.2,.09,.05)*(i==3?.05:.3);}
float rough(vec2 p){return 0.;}
float gh(vec2 p){return -.4;}
vec2 scene(vec3 p){vec2 r=vec2(1e3,0);vec3 q;
  r=mn(r,p.y,18.);float ce=3.1-p.y;vec2 g=vec2(p.x,mod(p.z,7.5)-5.);float pn=max(abs(g.x)-.62,abs(g.y)-1.6);r=mn(r,max(ce,-max(pn,-.12+0.*ce-ce*0.-1.)),10.);r=mn(r,max(max(pn+.04,abs(p.y-3.12)-.05),-1e3),mod(floor(p.z/7.5),4.)==1.?4.:15.);
  float s=sign(p.x),x=2.35-abs(p.x);float z=mod(p.z,6.)-3.;float o=max(abs(z)-2.1,abs(p.y-1.62)-.72);float w=max(x,-max(o,-(x+.6)));r=mn(r,w,18.);r=mn(r,max(max(o,min(abs(abs(z)-1.05)-.03,1e3)),abs(x+.12)-.03),4.);r=mn(r,max(abs(x-.02)-.05,abs(p.y-.82)-.05),4.);
  r=mn(r,max(x-.06,abs(p.y-.08)-.08),4.);r=mn(r,max(x-.09,min(abs(abs(z)-2.95)-.09,1e3)),18.);
  float bx1=abs(p.x)-2.95;r=mn(r,5.6-abs(p.x),18.);if(abs(p.x)>2.9){q=vec3(abs(p.x)-3.9,p.y,z);float t=bx(q-vec3(0,.85,0),vec3(.6,.04,1.8));t=min(t,bx(vec3(q.x,q.y-.4,abs(q.z)-1.6),vec3(.5,.42,.05)));for(int i=Z;i<4;i++){float f=float(i);t=min(t,cyl(q-vec3(.1,1.05,f*.75-1.1),.09+.08*h1(f+floor(p.z/6.)),.2+.14*h1(f)));}r=mn(r,t,10.);r=mn(r,bx(q-vec3(1.2,1.5,.6),vec3(.3,1.4,.6)),6.);}
  q=p-vec3(0,0,46.);r=mn(r,-q.z,18.);r=mn(r,max(bx(q-vec3(0,1.2,0),vec3(1.15,1.25,.12)),.02-abs(q.x)),4.);r=mn(r,bx(vec3(abs(q.x)-.55,q.y-1.65,q.z+.1),vec3(.18,.32,.05)),K<.5?15.:16.);r=mn(r,bx(q-vec3(0,2.72,-.1),vec3(.42,.1,.05)),16.);
  if(K>.5){q=vec3(abs(p.x)-2.28,p.y-2.5,0.);for(int i=Z;i<3;i++){float zz=8.+float(i)*12.,sg=i==1?1.:-1.;r=mn(r,bx(p-vec3(2.28*sg,2.5,zz),vec3(.07,.09,.16)),16.);}}
  q=p-vec3(.95,0,9.5);q.xz=rot(.35)*q.xz;if(bx(q-vec3(0,.6,0),vec3(.6,.8,1.3))<.6){float t=bx(q-vec3(0,.82,0),vec3(.34,.05,.95))-.03;t=min(t,cap(vec3(abs(q.x),q.y,q.z),vec3(.3,.8,.8),vec3(.3,.1,-.7),.018));t=min(t,cap(vec3(abs(q.x),q.y,q.z),vec3(.3,.8,-.8),vec3(.3,.1,.7),.018));t=min(t,length(vec3(abs(q.x)-.3,q.y-.08,abs(q.z)-.72))-.075);r=mn(r,t,10.);}
  q=p-vec3(-1.5,0,15.);r=mn(r,min(cyl(q-vec3(0,.02,0),.28,.03),min(cap(q,vec3(0),vec3(0,1.9,0),.018),bx(q-vec3(0,1.62,0),vec3(.09,.16,.04)))),10.);
  q=p-vec3(-.5,0,6.4);r=mn(r,max(length(q-vec3(0,-.28,0))-.42,.0-p.y),4.);for(int i=Z;i<6;i++){float f=float(i);q=p-vec3((h1(f)-.5)*2.6,.012,4.+f*1.7);q.xz=rot(f*1.9)*q.xz;r=mn(r,bx(q,vec3(.11,.004,.15)),10.);}
  return r;}
