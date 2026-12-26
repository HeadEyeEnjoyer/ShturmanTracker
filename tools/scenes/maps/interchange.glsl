#define RO vec3(0.,2.,0)
#define LOOK vec3(.0,.1,1.)
#define NL 3
#define FOG .7
vec3 lp(int i){return i==0?vec3(-3.4,7.7,34.):i==1?vec3(7.1,7.7,62.):vec3(0.,13.,97.);} vec3 lc(int i){return i==0?vec3(1.,.6,.27)*.9:i==1?vec3(1.,.6,.27)*.6*max(K,D):vec3(1.2,.16,.08)*2.6*max(K,D*.8);}
float rough(vec2 p){return smoothstep(30.,38.,abs(p.x));}
float gh(vec2 p){return rough(p)*(f2(p*.2)*2.-.4)+(f2(p*1.7)-.5)*.06;}
float seg(vec2 p,vec2 a,vec2 b){vec2 q=p-a,e=b-a;return length(q-e*clamp(dot(q,e)/dot(e,e),0.,1.));}
float ultra(vec2 p){p.x+=8.4;float d=1e3;d=min(d,seg(p,vec2(0,3),vec2(0,.5)));d=min(d,seg(p,vec2(0,.2),vec2(2,.2)));d=min(d,seg(p,vec2(2,.5),vec2(2,3)));d=min(d,seg(p,vec2(4,3),vec2(4,.2)));d=min(d,seg(p,vec2(4,.2),vec2(5.8,.2)));d=min(d,seg(p,vec2(7,3),vec2(9.4,3)));d=min(d,seg(p,vec2(8.2,3),vec2(8.2,.2)));d=min(d,seg(p,vec2(11,.2),vec2(11,3)));d=min(d,seg(p,vec2(11,3),vec2(12.8,3)));d=min(d,seg(p,vec2(12.8,3),vec2(12.8,1.6)));d=min(d,seg(p,vec2(12.8,1.6),vec2(11,1.6)));d=min(d,seg(p,vec2(11.6,1.6),vec2(13,.2)));d=min(d,seg(p,vec2(14.4,.2),vec2(15.6,3)));d=min(d,seg(p,vec2(15.6,3),vec2(16.8,.2)));return min(d,seg(p,vec2(14.9,1.2),vec2(16.3,1.2)))-.28;}
vec2 scene(vec3 p){vec2 r=vec2(1e3,0);vec3 q;
  r=m2(r,bld(p-vec3(-37.,-.2,118.),vec3(24.,6.,18.),vec2(6.,5.8),.2));r=m2(r,bld(p-vec3(37.,-.2,118.),vec3(24.,6.,18.),vec2(6.,5.8),.35));
  q=p-vec3(0,0,114.);float b=bx(q-vec3(0,9.,0),vec3(14.,9.2,15.));if(b<2.){float g=max(abs(q.x)-10.5,q.y-7.);b=max(b,-max(g,-(b+1.2)));float i=bx(q-vec3(0,9.,0),vec3(12.6,8.8,13.7));r=mn(r,b,2.);r=mn(r,i,14.);float fr=max(max(g,abs(q.z+14.6)-.08),min(abs(mod(q.x,2.6)-1.3)-.07,abs(q.y-3.6)-.07));r=mn(r,fr,4.);r=mn(r,max(ultra(vec2(q.x,q.y-11.6)),abs(q.z+15.3)-.22),16.);}else r=mn(r,b,2.);
  float x=p.x+24.;q=vec3(x,p.y,mod(p.z,22.)-11.);if(p.z>8.&&p.z<200.){float o=bx(vec3(x,p.y-10.,0),vec3(6.,.7,1.));o=min(o,bx(vec3(abs(x)-5.8,p.y-11.2,0),vec3(.12,.55,1.)));o=min(o,bx(q-vec3(0,4.6,0),vec3(1.,4.8,1.2)));o=min(o,bx(q-vec3(0,8.7,0),vec3(4.6,.7,1.3)));r=mn(r,o,2.);}
  for(int i=Z;i<9;i++){float f=float(i);vec3 c=vec3(mod(f*7.3,24.)-9.+h1(f)*2.,0.,17.+f*6.4);if(abs(c.x)<2.4&&f<4.)c.x+=6.;q=p-c;q.xz=rot((h1(f+4.)-.5)*.7+(mod(f,2.)<1.?0.:3.14))*q.xz;r=m2(r,car(q));}
  r=mn(r,post(p-vec3(-5.3,0,34.),1.),4.);r=mn(r,bx(p-vec3(-3.4,7.79,34.),vec3(.28,.03,.1)),15.);r=mn(r,post(p-vec3(9.,0,62.),-1.),4.);r=mn(r,post(p-vec3(15.,0,30.),-1.),4.);
  vec2 c=vec2(7.,8.),id=floor(p.xz/c);float d=1e3;if(p.x>20.)for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){vec2 g=id+vec2(i,j);float h=h2(g*1.31+3.7);vec2 o=(g+.5+(vec2(h2(g+9.1),h2(g+5.3))-.5)*.7)*c;if(o.x<24.||h<.3||o.y>92.||o.y<14.)continue;d=min(d,pine(p-vec3(o.x,gh(o)-.2,o.y),8.+h*9.,h));}else d=22.-p.x;
  return mn(r,d,8.);}
