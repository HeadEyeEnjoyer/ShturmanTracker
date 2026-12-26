#define RO vec3(0.,1.8,0)
#define LOOK vec3(.05,.15,1.)
#define NL 2
#define FOG .6
#define GS .55
vec3 lp(int i){return i==0?vec3(-7.1,7.7,34.):vec3(20.,33.5,118.);} vec3 lc(int i){return i==0?vec3(1.,.6,.27):vec3(1.3,.12,.07)*.7;}
float rough(vec2 p){return smoothstep(5.,8.,abs(p.x+1.));}
float gh(vec2 p){float r=rough(p);float h=exp(-dot(p-vec2(20.,122.),p-vec2(20.,122.))/1300.)*21.;float m=smoothstep(150.,320.,p.y);return r*(f2(p*.3)*1.2-.3)+(f2(p*1.7)-.5)*mix(.05,.25,r)+h+m*(f2(p*.012+5.)*150.-20.+f2(p*.05)*16.);}
vec2 scene(vec3 p){vec2 r=vec2(1e3,0);vec3 q;
  r=m2(r,bld(p-vec3(-21.,-.3,48.),vec3(7.,7.4,17.),vec2(3.3,3.4),.4));r=m2(r,bld(p-vec3(-17.,-.3,96.),vec3(8.,9.,14.),vec2(3.3,3.4),.7));r=m2(r,bld(p-vec3(38.,-.3,78.),vec3(9.,5.6,17.),vec2(3.3,3.4),.3));
  q=p-vec3(20.,20.4,122.);{r=mn(r,cyl(q-vec3(0,2.,0),5.6,3.2),2.);vec3 z=q-vec3(0,10.6,0);float d=length(z)-7.6;if(d<1.){vec3 n=normalize(z);float a=atan(n.z,n.x)*3.183,e=asin(n.y)*3.183;vec2 g=vec2(a+mod(floor(e),2.)*.5,e);d-=.13*smoothstep(.1,.02,min(min(fract(g.x),1.-fract(g.x)),min(fract(g.y),1.-fract(g.y))));}r=mn(r,d,10.);
    vec3 a=q-vec3(-13.,-.5,-2.);r=mn(r,max(lattice(a,.8,2.),abs(a.y-5.)-6.)*.8,4.);a-=vec3(0,11.5,0);a.yz=rot(.6)*a.yz;a.xy=rot(.4)*a.xy;float s=max(abs(length(a-vec3(0,4.4,0))-4.4)-.09,a.y-1.5);r=mn(r,s,10.);a=q-vec3(0.,18.,0);r=mn(r,cap(a,vec3(0),vec3(0,3.,0),.08),4.);}
  q=p-vec3(8.6,.35,27.);q.xz=rot(1.05)*q.xz;if(bx(q-vec3(0,1.,1.),vec3(2.2,1.6,6.))<1.){float h=max(bx(q-vec3(0,1.05,0),vec3(1.05,.42,3.2)),dot(q-vec3(0,1.2,3.),normalize(vec3(0,.8,.6))));for(int i=Z;i<2;i++){vec3 w=vec3(abs(q.x)-1.3,q.y-.55,q.z);float t=length(max(abs(w)-vec3(.27,.28,2.7),0.))-.2;h=min(h,t+.02*sin(q.z*22.));}h=min(h,bx(vec3(abs(q.x)-1.3,q.y-1.12,q.z),vec3(.36,.04,3.2)));vec3 u=q-vec3(0,1.75,-.2);float t=length(u*vec3(.72,1.7,.62))-.92;h=min(h,t*.7);h=min(h,cap(q,vec3(0,1.85,1.),vec3(0,2.15,5.6),.085));h=min(h,cyl(q-vec3(.4,2.3,-.5),.3,.12));r=mn(r,h*.85,7.);}else r=mn(r,bx(q-vec3(0,1.,1.),vec3(2.2,1.6,6.))+.4,7.);
  r=mn(r,post(p-vec3(-9.,0,34.),1.),4.);r=mn(r,bx(p-vec3(-7.1,7.79,34.),vec3(.28,.03,.1)),15.);
  if(p.x>5.&&p.z<70.&&p.z>8.)r=mn(r,fence(vec3(13.8-p.x,p.y,p.z)),4.);
  q=p-vec3(-4.4,0,20.);q.xz=rot(.3)*q.xz;r=mn(r,min(bx(q-vec3(0,.45,0),vec3(1.5,.45,.28)),bx(q-vec3(0,.12,0),vec3(1.5,.12,.5))),2.);r=mn(r,hog(p-vec3(-2.6,0,38.)),4.);r=mn(r,hog(p-vec3(2.2,0,41.)),4.);
  vec2 c=vec2(6.5,7.),id=floor(p.xz/c);float d=1e3;for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){vec2 g=id+vec2(i,j);float h=h2(g*1.31+3.7);vec2 o=(g+.5+(vec2(h2(g+9.1),h2(g+5.3))-.5)*.7)*c;if(abs(o.x)<15.||h<.3||o.y<10.||o.y>150.||(o.x<0.&&o.x>-32.&&o.y>26.&&o.y<114.)||(o.x>26.&&o.x<50.&&o.y>56.&&o.y<98.)||length(o-vec2(20.,122.))<20.)continue;d=min(d,pine(p-vec3(o.x,gh(o)-.2,o.y),8.+h*10.,h));}
  return mn(r,d,8.);}
