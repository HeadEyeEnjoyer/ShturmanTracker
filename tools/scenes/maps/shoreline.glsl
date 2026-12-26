#define RO vec3(0.,2.3,0)
#define LOOK vec3(.03,.075,1.)
#define NL 2
#define FOG .5
#define RIP .12
vec3 lp(int i){return i==0?vec3(-4.6,3.4,27.):vec3(6.,22.,143.);} vec3 lc(int i){return i==0?vec3(1.,.6,.27)*.22*(.4+.6*max(K,D)):vec3(1.,.6,.27)*1.2*K;}
float rough(vec2 p){return 1.;}
float gh(vec2 p){float s=smoothstep(84.,150.,p.y+f2(p*.05)*14.);float n=smoothstep(9.,2.,p.y+f2(p*.3)*3.);return -2.+n*2.7+s*13.+(f2(p*.4)-.5)*.8+smoothstep(170.,320.,p.y)*f2(p*.012)*46.;}
vec2 scene(vec3 p){vec2 r=vec2(1e3,0);vec3 q;r=mn(r,p.y,11.);
  q=p-vec3(6.,10.2,152.);r=m2(r,bld(q,vec3(11.,8.2,8.),vec2(3.3,3.4),.15));r=m2(r,bld(q-vec3(-27.,0,3.),vec3(14.,6.4,7.),vec2(3.3,3.4),.5));r=m2(r,bld(q-vec3(27.,0,3.),vec3(14.,6.4,7.),vec2(3.3,3.4),.25));
  {vec3 z=q-vec3(0,16.4,0);r=mn(r,max(abs(z.x)*.32+z.y-3.7,max(abs(z.z)-8.6,-z.y))*.9,3.);float k=max(length(vec2(mod(q.x,3.)-1.5,q.z+9.6))-.36,max(abs(q.x)-7.6,abs(q.y-4.4)-4.6));r=mn(r,k,10.);r=mn(r,bx(q-vec3(0,9.3,-9.4),vec3(8.4,.5,1.4)),10.);r=mn(r,cyl(q-vec3(0,21.,0),1.7,2.4),10.);}
  q=p-vec3(58.,8.,190.);if(abs(q.x)<4.&&abs(q.z)<4.){float w=mix(2.6,.5,clamp(q.y/80.,0.,1.));r=mn(r,max(lattice(q,w,4.),q.y-80.)*.7,4.);}else r=mn(r,max(abs(q.x),abs(q.z))-2.8,4.);
  q=p-vec3(-6.,0,0);if(p.z<46.){float x=q.x;float d=bx(vec3(x,q.y-1.1,p.z-24.),vec3(1.2,.07,20.));d=max(d,-(max(abs(mod(p.z,.42)-.21)-.02,-1.)+0.)*step(9.,0.));d=min(d,max(length(vec2(abs(x)-1.15,mod(p.z,4.)-2.))-.11,max(abs(q.y-.3)-2.,abs(p.z-24.)-20.)));d=min(d,bx(vec3(abs(x)-1.15,q.y-2.1,p.z-24.),vec3(.04,.05,20.)));r=mn(r,d,19.);r=mn(r,cap(q,vec3(1.3,1.,27.),vec3(1.3,3.5,27.),.05),4.);r=mn(r,length(q-vec3(1.35,3.45,27.))-.1,15.);}
  q=p-vec3(5.4,.12,20.);q.xz=rot(-.9)*q.xz;q.xy=rot(.1)*q.xy;q.y-=.07*q.z*q.z;{float w=.95*(1.-pow(abs(q.z)/2.7,2.2));float o=max(max(abs(q.x)-max(w,0.)*(.65+q.y*.5),abs(q.z)-2.7),max(q.y-.55,-q.y-.35));o=max(o,-max(max(abs(q.x)-max(w-.09,0.)*(.65+q.y*.5),abs(q.z)-2.5),-q.y-.2));o=min(o,bx(q-vec3(0,.25,.3),vec3(.7,.04,.2)));r=mn(r,o*.6,19.);}
  vec2 c=vec2(6.,6.5),id=floor(p.xz/c);float d=1e3;for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){vec2 g=id+vec2(i,j);float h=h2(g*1.31+3.7);vec2 o=(g+.5+(vec2(h2(g+9.1),h2(g+5.3))-.5)*.7)*c;float y=gh(o);bool nr=o.y<16.&&abs(o.x)>11.&&o.y>6.;if(!nr&&(y<1.||h<.25||o.y<80.||o.y>200.||(abs(o.x-6.)<46.&&o.y>112.&&o.y<172.)))continue;d=min(d,pine(p-vec3(o.x,max(y,-.4)-.2,o.y),8.+h*9.,h));}
  return mn(r,d,8.);}
