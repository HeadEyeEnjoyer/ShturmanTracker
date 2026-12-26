#define RO vec3(0.,2.4,0)
#define LOOK vec3(.02,.13,1.)
#define NL 3
#define GS .4
#define FOG .55
#define ICE
#define EXTRA
vec3 lp(int i){return i==0?vec3(14.,33.5,92.):i==1?vec3(-7.,14.5,66.):vec3(25.,52.,108.);} vec3 lc(int i){return i==0?vec3(1.,.8,.52)*2.6*(.4+.6*max(K,D)):i==1?vec3(1.,.72,.4)*1.6*(.35+.65*max(K,D)):vec3(1.5,.1,.06)*.8;}
vec3 extra(vec3 p){vec3 q=p-vec3(5.,24.,86.);vec3 a=normalize(vec3(-.35,-.36,-1.));float s=dot(q,a);if(s<0.)return vec3(0);float d=length(q-a*s),w=.4+s*.09;return vec3(1.,.93,.75)*max(K,D*.6)*.9*exp(-d*d/(w*w)*2.)/(1.+s*.04);}
float rough(vec2 p){return 1.;}
float gh(vec2 p){float n=abs(f2(p*.13+2.)*2.-.95),k=abs(f2(p*.45)*2.-.95);float c=smoothstep(8.,3.,abs(p.x-2.+sin(p.y*.07)*3.));return (1.-smoothstep(0.,.5,n))*1.7*(1.-c)*(.6+f2(p*.5)*.6)+(1.-smoothstep(0.,.5,k))*.3+f2(p*.06)*1.2-.7;}
vec2 scene(vec3 p){vec2 r=vec2(1e3,0);vec3 q;
  q=p-vec3(12.,0,92.);q.xz=rot(.62)*q.xz;float b0=bx(q-vec3(0,18.,0),vec3(11.,24.,46.));if(b0<2.){float zz=(q.z+42.)/84.;float bow=smoothstep(.36,0.,zz);float w=9.*(1.-bow*bow)*(.74+.26*smoothstep(-2.,9.,q.y));float top=11.+bow*3.4;float d=max(abs(q.x)-w,max(q.y-top,abs(q.z+ (q.y-4.)*.35*step(q.z,0.))-42.))*.7;r=mn(r,d,q.y>4.2?5.:4.);r=mn(r,max(abs(abs(q.x)-w+.1)-.06,max(q.y-top-1.1,max(top-q.y,abs(q.z)-41.)))*.7,10.);
    r=m2(r,bld(q-vec3(0,11.,6.),vec3(7.6,4.2,14.),vec2(2.4,2.8),0.));r=mn(r,bx(q-vec3(0,21.6,3.),vec3(7.,2.4,8.)),10.);float br=bx(q-vec3(0,25.6,0.),vec3(8.6,1.7,5.));float wi=max(abs(q.y-25.9)-.62,max(-(br+.1),abs(mod(q.x+q.z,1.6)-.8)-.66));r=mn(r,max(br,-wi),10.);r=mn(r,bx(q-vec3(0,25.6,0.),vec3(8.45,1.6,4.85)),15.);
    q-=vec3(0,27.,0);r=mn(r,max(lattice(q-vec3(0,8.,0),1.,2.6),abs(q.y-9.)-9.)*.8,4.);r=mn(r,bx(q-vec3(0,12.,0),vec3(4.,.12,.12)),4.);r=mn(r,bx(q-vec3(0,14.4,-.6),vec3(2.4,.35,.2)),10.);q+=vec3(0,27.,0);r=mn(r,cyl(q-vec3(0,24.,15.),2.8,6.),5.);
    r=mn(r,cap(q,vec3(-4.,12.,-20.),vec3(-4.,21.,-20.),.5),4.);r=mn(r,cap(q,vec3(-4.,21.,-20.),vec3(-4.,17.,-35.),.35),4.);r=mn(r,cap(q,vec3(4.,12.,-20.),vec3(4.,21.,-20.),.5),4.);r=mn(r,cap(q,vec3(4.,21.,-20.),vec3(4.,24.,-34.),.35),4.);}else r=mn(r,b0+1.,10.);
  for(int i=Z;i<10;i++){float f=float(i);vec3 c=vec3((h1(f)-.5)*40.,.1,11.+f*4.4);if(abs(c.x-2.)<4.5)c.x+=c.x<2.?-6.:6.;q=p-c;float s=1.+h1(f+3.)*1.9;if(length(q)<s*3.){q.xz=rot(f*2.1)*q.xz;q.xy=rot(.5+h1(f+8.)*.6)*q.xy;float d=bx(q,vec3(s*1.2,s*.22,s))-.05;d=min(d,bx(q-vec3(.4,s*.4,.3),vec3(s*.7,s*.16,s*.8))-.04);r=mn(r,(d+(f3(q*2.)-.5)*.16)*.8,12.);}else r=mn(r,length(q)-s*2.2,12.);}
  return r;}
