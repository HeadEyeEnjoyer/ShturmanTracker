#define RO vec3(-.3,1.75,0)
#define LOOK vec3(.035,.105,1.)
#define NL 2
vec3 lp(int i){return vec3(4.7,7.7,30.+float(i)*27.);} vec3 lc(int i){return i==0?vec3(1.,.6,.27):vec3(1.,.6,.27)*.35*K;}
float rough(vec2 p){return smoothstep(3.6,6.5,abs(p.x+sin(p.y*.03)*1.5));}
float gh(vec2 p){float r=rough(p);return r*(f2(p*.35)*1.1-.25)+(f2(p*1.7)-.5)*mix(.05,.25,r)-(1.-smoothstep(0.,.35,abs(abs(p.x)-1.3)))*.05;}
vec2 scene(vec3 p){vec2 r=vec2(1e3,0);vec3 q;
  r=m2(r,bld(p-vec3(-19.,-.3,52.),vec3(7.,5.6,19.),vec2(3.3,3.4),.55));r=m2(r,bld(p-vec3(27.,-.3,66.),vec3(11.,4.2,24.),vec2(5.2,4.2),.25));r=m2(r,bld(p-vec3(-9.,-.4,112.),vec3(15.,8.4,6.),vec2(3.3,3.4),1.1));
  r=mn(r,chim(p-vec3(27.,0,165.),86.,4.6,2.5),3.);r=mn(r,chim(p-vec3(42.,0,174.),71.,4.6,2.5),3.);r=mn(r,crane(p-vec3(-24.,0,150.)),4.);
  q=p-vec3(11.5,1.5,25.);q.xz=rot(.24)*q.xz;r=mn(r,cont(q,vec3(1.22,1.3,3.05)),5.);r=mn(r,cont(p-vec3(12.6,1.5,33.),vec3(1.22,1.3,3.05)),6.);q=p-vec3(12.2,4.12,31.6);q.xz=rot(-.12)*q.xz;r=mn(r,cont(q,vec3(1.22,1.3,3.05)),5.);
  q=p-vec3(-4.6,-.02,17.5);q.xz=rot(-.55)*q.xz;r=m2(r,car(q));q=p-vec3(4.9,0,46.);q.xz=rot(.18)*q.xz;r=m2(r,car(q));
  for(int i=Z;i<3;i++){vec3 l=vec3(6.6,0,30.+float(i)*27.);r=mn(r,post(p-l,-1.),4.);r=mn(r,bx(p-l-vec3(-1.9,7.79,0),vec3(.28,.03,.1)),i==0?15.:4.);}
  if(p.x<-6.&&p.z<44.&&p.z>4.&&!(p.z>20.&&p.z<25.))r=mn(r,fence(p+vec3(8.4,0,0)),4.);
  vec2 c=vec2(6.5,7.),id=floor(p.xz/c);float d=1e3;
  for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){vec2 g=id+vec2(i,j);float h=h2(g*1.31+3.7);vec2 o=(g+.5+(vec2(h2(g+9.1),h2(g+5.3))-.5)*.7)*c;float e=abs(o.x)-(12.+o.y*.13+n2(o*.07)*9.);if(e<0.||o.y<9.||h<.22||o.y>150.)continue;if(o.x<0.&&o.y>28.&&o.y<74.&&o.x>-34.)continue;if(o.x>0.&&o.y>34.&&o.y<96.&&o.x<44.)continue;d=min(d,pine(p-vec3(o.x,gh(o)-.2,o.y),9.+h*11.,h));}
  return mn(r,d,8.);}
