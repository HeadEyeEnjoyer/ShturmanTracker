#define RO vec3(0.,3.,0)
#define LOOK vec3(.06,.12,1.)
#define NL 2
#define FOG .8
#define RIP .16
#define EXTRA
vec3 lp(int i){return i==0?vec3(12.,33.,84.):vec3(20.4,9.2,78.);} vec3 lc(int i){return i==0?vec3(1.,.86,.6)*3.2:vec3(1.,.55,.22)*.6*max(K,D);}
float rough(vec2 p){return 1.;}
float gh(vec2 p){vec2 q=(p-vec2(13.,86.))/vec2(26.,19.);float i=exp(-dot(q,q)*1.4)*11.;float s=smoothstep(26.,6.,p.y+f2(p*.12)*16.-abs(p.x)*.2);return -2.4+max(i,s*3.6)+(f2(p*.5)-.5)*2.2*smoothstep(-3.,1.5,max(i,s*4.)-2.4)+(f2(p*2.)-.5)*.25;}
vec3 extra(vec3 p){vec3 l=vec3(12.,33.,84.),q=p-l;vec3 a=normalize(vec3(-.93,-.03,-.36));float s=dot(q,a);float d=length(q-a*s);float w=.9+abs(s)*.075;return vec3(1.,.88,.62)*mix(.55,1.5,max(K,D*.6))*exp(-d*d/(w*w)*2.2)/(1.+abs(s)*.028)*2.2;}
vec2 scene(vec3 p){vec2 r=vec2(1e3,0);vec3 q;r=mn(r,p.y,11.);
  q=p-vec3(12.,7.4,84.);if(length(q.xz)<8.){float H=23.;float a=length(q.xz)-mix(3.1,2.05,clamp(q.y/H,0.,1.));float d=max(a,q.y-H);d=max(d,-bx(q-vec3(0,1.6,-3.),vec3(.7,1.4,1.)));d=max(d,-(max(max(abs(q.x)-.35,abs(mod(q.y,6.)-3.)-.7),max(q.z,4.-q.y))));r=mn(r,d,10.);r=mn(r,cyl(q-vec3(0,H+.2,0),3.,.22),4.);r=mn(r,max(abs(length(q.xz)-2.9)-.04,max(min(abs(q.y-H-1.4)-.05,abs(mod(atan(q.z,q.x)*4.,1.)-.5)*.7-.05),abs(q.y-H-.9)-.6)),4.);float gl=max(abs(length(q.xz)-1.6)-.05,abs(q.y-H-2.)-1.6);gl=max(gl,min(abs(mod(atan(q.z,q.x)*1.91,1.)-.5)*1.6-.06,abs(q.y-H-2.)-.05));r=mn(r,gl,4.);r=mn(r,length(q-vec3(0,H+2.6,0))-.62,15.);vec3 z=q-vec3(0,H+3.6,0);r=mn(r,max(length(z.xz)+z.y*1.1-2.1,-z.y)*.6,3.);}else r=mn(r,length(q.xz)-6.,10.);
  q=p-vec3(21.,6.6,80.);r=m2(r,bld(q,vec3(3.4,2.1,3.),vec2(2.3,3.4),0.));{vec3 z=q-vec3(0,4.1,0);r=mn(r,max(abs(z.x)*.6+z.y-2.4,max(abs(z.z)-3.5,-z.y))*.8,3.);}
  for(int i=Z;i<9;i++){float f=float(i),s=.7+h1(f*3.1)*1.5;vec3 c=vec3((h1(f)-.5)*34.,-.1,12.+f*4.6);if(abs(c.x)<3.5)c.x+=7.;r=mn(r,rock(p-c,s),13.);}
  q=p-vec3(-5.6,.4,17.);q.xz=rot(-1.05)*q.xz;q.xy=rot(.18)*q.xy;q.y-=.05*q.z*q.z;{float w=1.1*(1.-pow(abs(q.z)/3.4,2.2));float o=max(max(abs(q.x)-max(w,0.)*(.65+q.y*.45),abs(q.z)-3.4),max(q.y-.7,-q.y-.45));o=max(o,-max(max(abs(q.x)-max(w-.1,0.)*(.65+q.y*.45),abs(q.z)-3.1),-q.y-.25));r=mn(r,o*.6,19.);}
  vec2 c=vec2(6.,6.5),id=floor(p.xz/c);float d=1e3;for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){vec2 g=id+vec2(i,j);float h=h2(g*1.31+3.7);vec2 o=(g+.5+(vec2(h2(g+9.1),h2(g+5.3))-.5)*.7)*c;float y=gh(o);if(y<.9||h<.3||o.y<8.||(o.y<40.&&abs(o.x)<11.)||length(o-vec2(16.,82.))<9.)continue;d=min(d,pine(p-vec3(o.x,y-.2,o.y),7.+h*8.,h));}
  return mn(r,d,8.);}
