#define RO vec3(0.,2.6,0)
#define LOOK vec3(.02,.07,1.)
#define NL 1
#define GS .5
vec3 lp(int i){return vec3(9.,7.6,31.);} vec3 lc(int i){return vec3(1.,.55,.22)*.4*max(K,D*.5);}
float lake(vec2 p){return smoothstep(1.,.75,length((p-vec2(-4.,58.))/vec2(30.,30.))+(f2(p*.08)-.5)*.35);}
float rough(vec2 p){return 1.;}
float gh(vec2 p){float m=smoothstep(110.,300.,p.y);return f2(p*.16)*2.4-.6+(f2(p*1.5)-.5)*.3-lake(p)*3.2+m*(f2(p*.013+2.)*120.-22.+f2(p*.06)*14.);}
vec2 scene(vec3 p){vec2 r=vec2(1e3,0);vec3 q;r=mn(r,p.y+.35,11.);
  q=p-vec3(9.,.6,31.);if(bx(q-vec3(0,5.,0),vec3(3.,6.,3.))<1.){vec3 a=vec3(abs(q.x),q.y,abs(q.z));float d=cap(a,vec3(1.9,-1.,1.9),vec3(1.15,5.,1.15),.11);float s=mix(1.9,1.15,clamp(q.y/5.,0.,1.));d=min(d,max(abs(a.z-s)-.05,abs(abs(q.x)/s-abs(mod(q.y,2.5)/2.5*2.-1.))*s*.6-.05)+max(q.y-5.,0.));d=min(d,max(abs(a.x-s)-.05,abs(abs(q.z)/s-abs(mod(q.y,2.5)/2.5*2.-1.))*s*.6-.05)+max(q.y-5.,0.));
    d=min(d,bx(q-vec3(0,5.1,0),vec3(1.6,.09,1.6)));float w=bx(q-vec3(0,6.3,0),vec3(1.35,1.2,1.35));w=max(w,-bx(q-vec3(0,6.3,0),vec3(1.22,1.1,1.22)));w=max(w,-bx(q-vec3(0,6.7,0),vec3(1.,.42,2.)));w=max(w,-bx(q-vec3(0,6.7,0),vec3(2.,.42,1.)));d=min(d,w);vec3 z=q-vec3(0,7.9,0);d=min(d,max(max(abs(z.x)*.5+z.y-.55,abs(z.z)-1.7),max(-z.y-abs(0.),abs(z.x)-1.8)));r=mn(r,d*.7,19.);}else r=mn(r,bx(q-vec3(0,5.,0),vec3(3.,6.,3.))+.3,19.);
  q=p-vec3(-6.5,.4,13.);q.xz=rot(.35)*q.xz;for(int i=Z;i<6;i++){float f=float(i);vec3 c=vec3(f<3.?f*.62-.62:f<5.?f*.62-2.17:0.,f<3.?.3:f<5.?.82:1.34,0);r=mn(r,max(length((q-c).xy)-.3,abs(q.z)-2.4-h1(f)*.4),19.);}
  vec2 c=vec2(5.8,6.2),id=floor(p.xz/c);float d=1e3;
  for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){vec2 g=id+vec2(i,j);float h=h2(g*1.31+1.7);vec2 o=(g+.5+(vec2(h2(g+9.1),h2(g+5.3))-.5)*.75)*c;if(lake(o)>.02||h<.14||o.y<10.||o.y>170.||(abs(o.x)<8.+n2(o*.2)*3.&&o.y<40.)||length(o-vec2(9.,31.))<5.)continue;d=min(d,pine(p-vec3(o.x,gh(o)-.2,o.y),10.+h*12.,h));}
  return mn(r,d,8.);}
