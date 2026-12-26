#define RO vec3(0.,1.8,0)
#define LOOK vec3(.02,.27,1.)
#define FOC .95
#define NL 2
vec3 lp(int i){return i==0?vec3(-5.1,7.7,30.):vec3(6.1,7.7,54.);} vec3 lc(int i){return vec3(1.,.66,.36)*(i==0?1.:max(K,D)*.8);}
float rough(vec2 p){return smoothstep(24.,30.,abs(p.x));}
float gh(vec2 p){return smoothstep(7.6,7.75,abs(p.x))*.18+smoothstep(8.,13.,abs(p.x))*smoothstep(.5,.75,f2(p*.12+4.))*f2(p*.7)*1.6+(f2(p*2.)-.5)*.06;}
float tw(vec3 p,vec3 b,float s){p.y-=b.y;float d=bx(p,b);return max(d,p.y-b.y+(p.x+b.x)*s)*(s>0.?.8:1.);}
vec2 scene(vec3 p){vec2 r=vec2(1e3,0);vec3 q;
  r=mn(r,tw(p-vec3(5.,0,118.),vec3(12.,41.,12.),.6),14.);r=mn(r,cap(p,vec3(-5.,80.,118.),vec3(-5.,97.,118.),.25),4.);r=mn(r,tw(p-vec3(-31.,0,126.),vec3(10.,38.,10.),0.),14.);r=mn(r,tw(p-vec3(43.,0,132.),vec3(11.,44.,11.),.5),14.);r=mn(r,tw(p-vec3(-62.,0,150.),vec3(12.,50.,12.),.4),14.);r=mn(r,tw(p-vec3(-20.,0,185.),vec3(10.,58.,10.),0.),14.);r=mn(r,tw(p-vec3(30.,0,196.),vec3(11.,68.,11.),0.),14.);
  r=m2(r,bld(p-vec3(-21.,0,36.),vec3(9.,6.8,16.),vec2(3.3,3.4),.6));r=m2(r,bld(p-vec3(-21.,0,76.),vec3(9.,11.9,15.),vec2(3.3,3.4),.3));r=m2(r,bld(p-vec3(22.,0,42.),vec3(9.6,8.5,18.),vec2(3.3,3.4),.9));
  q=p-vec3(24.,0,84.);if(bx(q-vec3(0,12.,0),vec3(9.,13.,11.))<1.){float d=max(abs(mod(q.y,4.)-2.)-.2,bx(q-vec3(0,11.,0),vec3(8.5,11.3,10.5)));vec2 g=abs(mod(q.xz+2.6,5.2)-2.6)-.28;d=min(d,max(max(g.x,g.y),bx(q-vec3(0,11.,0),vec3(8.3,12.6,10.3))));r=mn(r,d,2.);}else r=mn(r,bx(q-vec3(0,12.,0),vec3(9.,13.,11.))+.3,2.);
  r=mn(r,crane(p-vec3(20.,-14.,104.)),4.);
  for(int i=Z;i<5;i++){float f=float(i);q=p-vec3(mod(f*5.3,11.)-5.4,0,15.+f*9.);if(abs(q.x+p.x*0.)>0.)q.xz=rot((h1(f+2.)-.5)*1.1)*q.xz;r=m2(r,car(q));}
  for(int i=Z;i<4;i++){float f=float(i);q=p-vec3(-1.8+f*2.1,0,24.+h1(f)*1.2);q.xz=rot(h1(f+7.)*.5)*q.xz;r=mn(r,min(bx(q-vec3(0,.45,0),vec3(.95,.45,.12+max(.3-q.y,0.)*.5)),1e3),2.);}
  r=mn(r,hog(p-vec3(3.2,0,13.)),4.);r=mn(r,hog(p-vec3(-3.4,0,36.)),4.);
  r=mn(r,post(p-vec3(-7.,.1,30.),1.),4.);r=mn(r,bx(p-vec3(-5.1,7.89,30.),vec3(.28,.03,.1)),15.);r=mn(r,post(p-vec3(8.,.1,54.),-1.),4.);
  return r;}
