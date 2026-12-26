#define INDOOR
#define NOSUN
#define FOG 1.8
#define AMB vec3(.012,.0095,.007)
#define LAMP vec3(3.4,2.1,.95)
#define GLOW 1.5
#define RO vec3(-.2,1.6,0)
#define LOOK vec3(.01,.045,1.)
#define FOC .85
#define NL 4
#define WET 1.4
vec3 lp(int i){return vec3(.0+.2*sin(float(i)*2.),3.05,7.+float(i)*10.);} vec3 lc(int i){return vec3(1.,.58,.26)*(i==1?.06:.24);}
float rough(vec2 p){return .15;}
float gh(vec2 p){return (f2(p*1.8)-.5)*.09+smoothstep(1.7,2.6,abs(p.x))*.22;}
vec2 scene(vec3 p){vec2 r=vec2(1e3,0);vec3 q;
  float z=mod(p.z,5.)-2.5;vec2 c=vec2(p.x,max(p.y-1.9,0.));float v=2.75-length(c);float side=max(abs(z)-.9,length(vec2(p.x*0.,max(p.y-1.5,0.)))-.85);v=max(v,-max(side,-(4.6-abs(p.x))));
  float a=2.35-length(c);a=max(a,abs(z-2.1)-.32);float a2=2.35-length(c);a2=max(a2,abs(z+2.42)-.1);r=mn(r,min(v,min(a,a2)),17.);r=mn(r,max(4.7-abs(p.x),0.)+.0,17.);
  r=mn(r,58.-p.z,17.);
  for(int i=Z;i<4;i++){vec3 l=lp(i);r=mn(r,cap(p,l+vec3(0,.12,0),l+vec3(0,1.8,0),.012),4.);r=mn(r,cyl(p-l-vec3(0,.12,0),.035,.06),4.);r=mn(r,length(p-l)-.06,i==1?4.:15.);}
  r=mn(r,cap(vec3(abs(p.x),p.yz),vec3(2.2,2.75,-2.),vec3(2.2,2.75,58.),.07),7.);r=mn(r,cap(p,vec3(-2.38,2.45,-2.),vec3(-2.38,2.45,58.),.045),4.);
  q=p-vec3(.25,.02,23.4);if(length(q-vec3(0,1.,0))<1.8){float b=cap(q,vec3(0,.85,0),vec3(0,1.38,0),.2);b=min(b,length((q-vec3(0,1.68,0))*vec3(1.1,.9,1.))-.13);b=min(b,cap(vec3(abs(q.x),q.yz),vec3(.24,1.36,0),vec3(.31,.78,.02),.062));b=min(b,cap(vec3(abs(q.x),q.yz),vec3(.1,.85,0),vec3(.13,.02,0),.088));r=mn(r,b*.9,4.);}else r=mn(r,length(q-vec3(0,1.,0))-1.4,4.);
  for(int i=Z;i<7;i++){float f=float(i);vec3 o=vec3((h1(f)>.5?1.:-1.)*(1.5+h1(f+2.)*.6),.08,5.+f*3.1);q=p-o;q.xz=rot(f*2.3)*q.xz;q.xy=rot(h1(f+6.)*.6)*q.xy;r=mn(r,bx(q,vec3(.13,.07,.24)*(1.+h1(f+4.)))-.01,17.);}
  q=p-vec3(-1.75,.42,12.);r=mn(r,max(cyl(q,.32,.42),-cyl(q-vec3(0,.2,0),.28,.4)),7.);
  return r;}
