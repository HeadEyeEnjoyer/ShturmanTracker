#define RO vec3(-.6,1.75,0)
#define LOOK vec3(.03,.16,1.)
#define NL 3
vec3 lp(int i){return i==0?vec3(3.9,7.7,26.):i==1?vec3(-4.1,7.7,50.):vec3(3.9,7.7,78.);} vec3 lc(int i){return vec3(1.,.6,.27)*(i==0?1.:max(K,D)*.8);}
float rough(vec2 p){return 0.;}
float gh(vec2 p){float s=smoothstep(5.6,5.75,abs(p.x));float r=smoothstep(6.,10.,abs(p.x))*smoothstep(.45,.7,f2(p*.12+4.));return s*.18+r*f2(p*.7)*1.9+(f2(p*2.)-.5)*.07;}
vec2 scene(vec3 p){vec2 r=vec2(1e3,0);vec3 q;
  r=m2(r,bld(p-vec3(-17.,0,24.),vec3(8.4,10.2,13.),vec2(3.3,3.4),.3));r=m2(r,bld(p-vec3(-18.,0,56.),vec3(9.,13.6,14.),vec2(3.3,3.4),1.1));r=m2(r,bld(p-vec3(-17.,0,92.),vec3(8.,8.5,17.),vec2(3.3,3.4),.4));
  r=m2(r,bld(p-vec3(17.6,0,29.),vec3(8.6,13.6,15.),vec2(3.3,3.4),.45));r=m2(r,bld(p-vec3(17.,0,62.),vec3(8.,8.5,13.),vec2(3.3,3.4),1.3));r=m2(r,bld(p-vec3(18.,0,96.),vec3(9.,15.3,16.),vec2(3.3,3.4),.5));
  r=m2(r,bld(p-vec3(-6.,0,150.),vec3(14.,24.,9.),vec2(3.3,3.4),.9));r=m2(r,bld(p-vec3(17.,0,168.),vec3(12.,31.,9.),vec2(3.3,3.4),.4));r=mn(r,crane(p-vec3(-30.,-8.,176.)),4.);
  q=p-vec3(2.9,0,33.);q.xz=rot(.32)*q.xz;q.xy=rot(.05)*q.xy;if(bx(q-vec3(0,1.6,0),vec3(1.4,1.7,5.6))<1.){float b=bx(q-vec3(0,1.75,0),vec3(1.15,1.3,5.3))-.1;float w=max(abs(q.y-2.15)-.45,max(abs(mod(q.z,1.5)-.75)-.6,abs(q.z)-5.));float g=max(w,-(b+.2));b=max(b,-g);b=max(b,-max(max(abs(q.x)-.95,abs(q.y-2.15)-.5),-(b+.2)));r=mn(r,b,7.);r=mn(r,bx(q-vec3(0,1.75,0),vec3(1.13,1.25,5.25)),20.);for(int i=Z;i<2;i++){vec3 z=q-vec3(0,.5,i==0?3.3:-3.2);r=mn(r,max(length(z.yz)-.5,abs(abs(z.x)-1.05)-.14),4.);}}else r=mn(r,bx(q-vec3(0,1.6,0),vec3(1.4,1.7,5.6))+.3,7.);
  q=p-vec3(-3.7,0,15.5);q.xz=rot(-.2)*q.xz;r=m2(r,car(q));q=p-vec3(-2.6,0,43.);q.xz=rot(.5)*q.xz;r=m2(r,car(q));q=p-vec3(3.6,0,60.);q.xz=rot(-.3)*q.xz;r=m2(r,car(q));
  r=mn(r,hog(p-vec3(1.2,0,18.)),4.);r=mn(r,hog(p-vec3(4.2,0,19.6)),4.);r=mn(r,hog(p-vec3(-.9,0,54.)),4.);
  r=mn(r,post(p-vec3(5.8,.1,26.),-1.),4.);r=mn(r,bx(p-vec3(3.9,7.89,26.),vec3(.28,.03,.1)),15.);r=mn(r,post(p-vec3(-6.,.1,50.),1.),4.);r=mn(r,post(p-vec3(5.8,.1,78.),-1.),4.);
  for(int i=Z;i<3;i++){float z=20.+float(i)*24.;float y=9.4-1.1*(1.-pow(p.x/9.,2.));r=mn(r,length(vec2(p.y-y,p.z-z))-.035+max(abs(p.x)-9.,0.),4.);}
  return r;}
