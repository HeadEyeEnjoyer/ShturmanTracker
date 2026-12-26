#define RO vec3(-.3,1.75,0)
#define LOOK vec3(.03,.13,1.)
#define NL 1
vec3 lp(int i){return vec3(3.,2.6,58.);} vec3 lc(int i){return vec3(1.,.55,.22)*.25*max(K,D*.6);}
float path(float z){return sin(z*.045)*3.;}
float rough(vec2 p){return smoothstep(1.6,4.,abs(p.x-path(p.y)));}
float gh(vec2 p){float r=rough(p);return r*(f2(p*.3)*1.6-.3)+(f2(p*1.7)-.5)*mix(.08,.3,r)-(1.-smoothstep(0.,.4,abs(abs(p.x-path(p.y))-.8)))*.09;}
vec2 scene(vec3 p){vec2 r=vec2(1e3,0);vec3 q;
  q=p-vec3(-34.,0,168.);r=m2(r,bld(q,vec3(13.,22.,9.),vec2(3.3,3.4),1.2));q=p-vec3(2.,0,190.);r=m2(r,bld(q,vec3(16.,29.,9.),vec2(3.3,3.4),1.4));
  q=p-vec3(45.,0,176.);r=m2(r,bld(q,vec3(12.,19.,9.),vec2(3.3,3.4),1.));r=mn(r,chim(p-vec3(26.,0,205.),84.,4.,2.3),3.);
  q=p-vec3(3.4,.1,24.);q.xz=rot(.5)*q.xz;r=m2(r,car(q));
  vec2 c=vec2(5.6,6.),id=floor(p.xz/c);float d=1e3;
  for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){vec2 g=id+vec2(i,j);float h=h2(g*1.31+3.7);vec2 o=(g+.5+(vec2(h2(g+9.1),h2(g+5.3))-.5)*.75)*c;float e=abs(o.x-path(o.y))-(5.2+o.y*.03+n2(o*.09)*5.);if(e<0.||o.y<7.||h<.12||o.y>150.)continue;d=min(d,pine(p-vec3(o.x,gh(o)-.2,o.y),9.+h*13.,h));}
  return mn(r,d,8.);}
