#version 300 es
precision highp float; precision highp int;
uniform vec2 R; uniform float F; uniform int Z; uniform float K; uniform float D; uniform float SN; out vec4 O;
float h1(float n){return fract(sin(n*127.1)*43758.5453);}
float h2(vec2 p){p=fract(p*vec2(123.34,456.21));p+=dot(p,p+45.32);return fract(p.x*p.y);}
float h3(vec3 p){p=fract(p*.3183099+.1);p*=17.;return fract(p.x*p.y*p.z*(p.x+p.y+p.z));}
float n2(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h2(i),h2(i+vec2(1,0)),f.x),mix(h2(i+vec2(0,1)),h2(i+vec2(1,1)),f.x),f.y);}
float n3(vec3 p){vec3 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(mix(h3(i),h3(i+vec3(1,0,0)),f.x),mix(h3(i+vec3(0,1,0)),h3(i+vec3(1,1,0)),f.x),f.y),mix(mix(h3(i+vec3(0,0,1)),h3(i+vec3(1,0,1)),f.x),mix(h3(i+vec3(0,1,1)),h3(i+vec3(1,1,1)),f.x),f.y),f.z);}
float f2(vec2 p){float s=0.,a=.5;for(int i=Z;i<5;i++){s+=a*n2(p);p=mat2(1.6,1.2,-1.2,1.6)*p;a*=.5;}return s;}
float f3(vec3 p){float s=0.,a=.5;for(int i=Z;i<4;i++){s+=a*n3(p);p=p*2.03+7.1;a*=.5;}return s;}
mat2 rot(float a){float c=cos(a),s=sin(a);return mat2(c,-s,s,c);}
float bx(vec3 p,vec3 b){vec3 q=abs(p)-b;return length(max(q,0.))+min(max(q.x,max(q.y,q.z)),0.);}
float cap(vec3 p,vec3 a,vec3 b,float r){vec3 pa=p-a,ba=b-a;return length(pa-ba*clamp(dot(pa,ba)/dot(ba,ba),0.,1.))-r;}
float cyl(vec3 p,float r,float h){return max(length(p.xz)-r,abs(p.y)-h);}
vec2 mn(vec2 a,float d,float m){return d<a.x?vec2(d,m):a;}
vec2 m2(vec2 a,vec2 b){return b.x<a.x?b:a;}
vec2 bld(vec3 p,vec3 b,vec2 cell,float ruin){
  p.y-=b.y;float o=bx(p,b);if(o>2.)return vec2(o,2.);p.y+=b.y;
  float n=f2(p.xz*.35+b.xz)*ruin,top=p.y-(2.*b.y-n*n*9.),d=max(o,top);
  float side=step(abs(abs(p.x)-b.x),abs(abs(p.z)-b.z)),u=mix(p.x,p.z,side);
  vec2 q=mod(vec2(u,p.y),cell)-.5*cell;
  float w=max(abs(q.x)-cell.x*.27,abs(q.y+.1)-cell.y*.27);
  d=max(d,-max(w,-(d+.45)));
  if(h2(floor(vec2(u,p.y)/cell)+b.xy)>.45){float bar=min(abs(q.x)-.04,abs(q.y+.35)-.035);d=min(d,max(max(w,bar),abs(max(o,top)+.2)-.03));}
  float yy=abs(mod(p.y+.5*cell.y,cell.y)-.5*cell.y)-.1;d=min(d,max(max(yy,o-.09),p.y-2.*b.y+3.));
  float i=max(bx(p-vec3(0,b.y,0),b-vec3(.44,0,.44)),top+.9);
  return i<d?vec2(i,9.):vec2(d,2.);}
float lattice(vec3 p,float w,float seg){vec3 q=vec3(abs(p.x),p.y,abs(p.z));float d=max(abs(q.x-w),abs(q.z-w))-.09*max(w,.8);
  float y=mod(p.y,seg)/seg,dx=abs(abs(p.x)/w-abs(y*2.-1.))*w*.7;d=min(d,max(max(dx,abs(q.z-w))-.05*max(w,1.),q.x-w));
  float dz=abs(abs(p.z)/w-abs(y*2.-1.))*w*.7;return min(d,max(max(dz,abs(q.x-w))-.05*max(w,1.),q.z-w));}
float pine(vec3 p,float H,float s){
  float r=length(p.xz);if(r>H*.3+1.)return r-H*.3;float a=atan(p.z,p.x),y=p.y;
  float tr=max(r-.16*(1.-y/H)-.03,y-H),k=y*1.55/(1.+H*.02)+s*3.,t=fract(k),id=floor(k);
  float lim=(H-y)*.235*smoothstep(H*.06,H*.2,y),br=.5+.5*sin(a*7.+id*2.4+s*9.+n2(vec2(a*2.,id))*2.);
  br=mix(.5,1.,br*br)*mix(.7,1.1,h1(id+s*31.));
  float rad=lim*(.42+.58*(1.-t))*br+(n3(vec3(p.x,p.y*2.5,p.z)*3.5)-.5)*.55;
  return min(tr,max(r-rad,max(y-H,1.5-y))*.42);}
float poly(vec2 p){vec2 v[9];v[0]=vec2(-2.05,.36);v[1]=vec2(-2.1,.84);v[2]=vec2(-1.3,.94);v[3]=vec2(-.92,1.4);v[4]=vec2(.34,1.43);v[5]=vec2(.98,.95);v[6]=vec2(1.98,.84);v[7]=vec2(2.1,.62);v[8]=vec2(2.06,.36);
  float d=dot(p-v[0],p-v[0]),s=1.;for(int i=Z,j=8;i<9;j=i,i++){vec2 e=v[j]-v[i],w=p-v[i],b=w-e*clamp(dot(w,e)/dot(e,e),0.,1.);d=min(d,dot(b,b));bvec3 c=bvec3(p.y>=v[i].y,p.y<v[j].y,e.x*w.y>e.y*w.x);if(all(c)||all(not(c)))s=-s;}return s*sqrt(d);}
vec2 car(vec3 p){float b=bx(p-vec3(0,.8,0),vec3(1.,.8,2.3));if(b>.6)return vec2(b,7.);
  float hw=.8-max(p.y-.92,0.)*.42,d=poly(p.zy),x=abs(p.x)-hw,o=length(max(vec2(d,x)+.06,0.))+min(max(d,x)+.06,0.)-.06;
  float g=max(max(d+.1,.99-p.y),max(abs(p.z+.28)-1.,-(abs(p.z+.3)-.045)));float fr=max(max(abs(p.x)-.62,abs(d)-.03),max(.99-p.y,p.y-1.36));
  vec2 r=vec2(o,7.);float cut=max(g,-(x+.05));if(-cut>o)r=vec2(-cut,20.);r=mn(r,max(fr-.012,0.)+.004,20.);
  for(int i=Z;i<2;i++){vec3 w=p-vec3(0,.31,i==0?1.32:-1.3);r.x=max(r.x,-max(length(w.yz)-.4,.55-abs(w.x)));r=mn(r,max(length(w.yz)-.31,abs(abs(w.x)-.7)-.1),4.);}
  return vec2(r.x*.85,r.y);}
float cont(vec3 p,vec3 b){float d=bx(p,b);if(d>.5)return d;float s=step(abs(abs(p.x)-b.x),abs(abs(p.z)-b.z)),u=mix(p.x,p.z,s),e=smoothstep(.12,.2,b.y-abs(p.y))*smoothstep(.12,.2,mix(b.x,b.z,s)-abs(u));return (d+e*.055*smoothstep(-.4,.4,sin(u*22.)))*.8;}
float post(vec3 q,float s){float d=cap(q,vec3(0),vec3(0,7.4,0),.085);d=min(d,cap(q,vec3(0,7.4,0),vec3(1.7*s,7.9,0),.05));return min(d,bx(q-vec3(1.9*s,7.88,0),vec3(.34,.07,.13)));}
float hog(vec3 p){p.y-=.55;float d=bx(p,vec3(1.1));if(d>.6)return d;vec3 a=normalize(vec3(1,1,1)),b=normalize(vec3(-1,1,.2)),c=normalize(vec3(.2,1,-1.));d=cap(p,-a,a,.09);d=min(d,cap(p,-b,b,.09));return min(d,cap(p,-c,c,.09));}
float fence(vec3 p){float z=mod(p.z,3.)-1.5;vec3 q=vec3(p.x,p.y,z);float d=cap(q,vec3(0,-.5,0),vec3(0,2.3,0),.05);d=min(d,cap(q,vec3(0,2.3,0),vec3(.4,2.7,0),.04));
  return min(d,max(max(abs(q.x)-.012,p.y-2.25),.03-min(abs(mod(p.z+p.y,.24)-.12),abs(mod(p.z-p.y,.24)-.12)))+.004);}
float chim(vec3 q,float H,float a,float b){float r=length(q.xz)-mix(a,b,q.y/H),d=min(r,max(abs(r-.1)-.14,abs(mod(q.y,11.)-5.5)-.2));return max(d,q.y-H)*.9;}
float crane(vec3 q){if(abs(q.z)>4.)return abs(q.z)-3.;float d=max(lattice(q,1.25,2.8),q.y-66.);vec3 j=q-vec3(16.,67.,0);d=min(d,max(lattice(j.yxz,.9,2.4),abs(j.x)-34.));d=min(d,bx(q-vec3(-15.,65.,0),vec3(3.,1.8,1.2)));d=min(d,cap(q,vec3(0,66.,0),vec3(0,76.,0),.3));d=min(d,cap(q,vec3(0,76.,0),vec3(46.,68.,0),.1));d=min(d,cap(q,vec3(0,76.,0),vec3(-16.,68.,0),.1));return min(d,cap(q,vec3(33.,67.,0),vec3(33.,38.,0),.07))*.8;}
float rock(vec3 p,float r){float d=length(p*vec3(1.,1.35,1.))-r;if(d>r)return d*.7;return (d+(f3(p*1.3/r+r)-.5)*r*.9)*.55;}
