const vec3 SUN=normalize(SUNDIR);
#ifdef ICE
#define SN 1.
#endif
vec2 map(vec3 p){vec2 r=vec2((p.y-gh(p.xz))*GS,1.);return m2(r,scene(p));}
vec2 march(vec3 o,vec3 d,float mx){float t=.05,m=0.,l=0.;for(int i=Z;i<520;i++){vec2 r=map(o+d*t);l=r.y;if(abs(r.x)<.0009*t+.0008){m=r.y;break;}t+=clamp(r.x,.002,3.+t*.03)*.8;if(t>mx)break;}return vec2(t,t>mx?0.:l);}
vec3 nor(vec3 p,float t){float e=.0012*t+.002;vec3 n=vec3(0);for(int i=Z;i<4;i++){vec3 k=.5773*(2.*vec3(float(((i+3)>>1)&1),float((i>>1)&1),float(i&1))-1.);n+=k*map(p+k*e).x;}return normalize(n);}
float ao(vec3 p,vec3 n,float g){float s=0.,k=1.;for(int i=1+Z;i<=6;i++){float h=.09*float(i*i)*.55;s+=max(h*g-map(p+n*h).x,0.)/g*k;k*=.62;}return clamp(1.-1.5*s,0.,1.);}
float shd(vec3 o,vec3 d,float mx){float t=.12,r=1.;for(int i=Z;i<60;i++){float h=map(o+d*t).x;r=min(r,8.*h/t);t+=clamp(h,.07,2.5);if(r<.01||t>mx)break;}return clamp(r,0.,1.);}
vec3 tint(vec3 a){a=mix(a,a*vec3(1.08,.81,.67),D);return mix(a,a*vec3(.11,.17,.28),K);}
#ifdef INDOOR
vec3 sky(vec3 d){return AMB;}
#ifndef SKYC
#define SKYC AMB
#endif
#else
vec3 sky(vec3 d){float y=max(d.y,0.);vec2 u=d.xz/(d.y+.22);float c=f2(u*1.3+3.),e=f2(u*3.1+c*2.);
  vec3 a=mix(vec3(.25,.275,.27),vec3(.035,.042,.045),pow(y,.38));a*=.34+1.15*smoothstep(.3,.78,c*.65+e*.35);a=mix(tint(a),a*vec3(.72,.76,.9),D*smoothstep(.12,.62,y))*(1.+SN*.25);
  a+=mix(mix(vec3(.18,.17,.14),vec3(.5,.22,.085),D),vec3(.05,.075,.11),K)*pow(max(dot(d,SUN),0.),mix(7.,5.,D));return a;}
#endif
float fogd(vec3 p){return FOG*(.0036+.022*exp(-max(p.y,0.)*.16)*smoothstep(.28,.75,f3(p*vec3(.045,.11,.045)))*1.7);}
vec3 shade(vec3 p,vec3 rd,float t,float m,out float wet){
  vec3 n=nor(p,t),al=vec3(.1),em=vec3(0);wet=0.;float g=f2(p.xz*2.3);
  if(m<1.5){float r=rough(p.xz);al=mix(vec3(.08,.078,.074),mix(vec3(.075,.063,.046),vec3(.065,.076,.043),smoothstep(.4,.62,g)),r)*(.55+.9*f2(p.xz*9.));wet=smoothstep(.5,.4,f2(p.xz*.42+7.))*(1.-r*.75)*WET;wet*=1.-SN*.8;n=normalize(mix(n,vec3(0,1,0),wet*.96));al*=mix(1.,.4,wet);}
  else if(m<2.5){float s=f3(vec3(p.x*.8,p.y*.14,p.z*.8));al=mix(vec3(.17,.165,.15),vec3(.07,.066,.058),smoothstep(.35,.7,s))*(.6+.6*f3(p*5.));al*=mix(.55,1.,smoothstep(0.,3.,p.y));al*=1.-.35*min(step(.96,fract(p.y/3.4))+step(.965,fract((p.x+p.z)/3.3)),1.);}
  else if(m<3.5){al=vec3(.13,.1,.085)*(.6+.7*f3(p*vec3(.7,.12,.7)));if(p.y>62.)al=mix(al,vec3(.2,.05,.035),.6*step(.5,fract(p.y/8.)));}
  else if(m<4.5)al=vec3(.05,.045,.04);
  else if(m<6.5){al=m<5.5?vec3(.13,.042,.028):vec3(.035,.07,.085);al=mix(al,vec3(.085,.043,.022),smoothstep(.48,.66,f3(p*vec3(2.,.6,2.))))*(.6+.7*f3(p*7.));}
  else if(m<7.5)al=mix(vec3(.07,.078,.072),vec3(.1,.045,.022),smoothstep(.4,.62,f3(p*3.)));
  else if(m<8.5)al=vec3(.016,.024,.017)*(.55+.9*n3(p*6.));
  else if(m<9.5){al=vec3(.006);em=vec3(.9,.47,.17)*step(.93,h2(floor((p.xz+p.zx)/3.3)+floor(p.y/3.4)*7.))*.2*(.35+.9*n3(p*1.7))*max(K,D*.6);}
  else if(m<10.5){al=mix(vec3(.3,.29,.265),vec3(.12,.085,.06),smoothstep(.45,.72,f3(p*vec3(.9,.18,.9))))*(.7+.4*f3(p*4.));}
  else if(m<11.5){al=vec3(.006,.010,.011);wet=1.;n=vec3(0,1,0);}
  else if(m<12.5){al=vec3(.23,.27,.29)*(.6+.6*f3(p*1.2));}
  else if(m<13.5){al=mix(vec3(.085,.082,.075),vec3(.035,.036,.032),smoothstep(.35,.65,f3(p*1.6)));}
  else if(m<14.5){vec2 c=vec2(mod(p.x+p.z,2.4),mod(p.y,3.8));float fr=step(c.x,.14)+step(c.y,.5);vec2 id=vec2(floor((p.x+p.z)/2.4),floor(p.y/3.8));al=mix(vec3(.018,.024,.026),vec3(.085,.09,.088),min(fr,1.));vec3 q=reflect(rd,n);if(fr<.5){em=sky(normalize(q+vec3(h2(id)-.5,h2(id+3.)-.5,0)*.08))*(.25+.3*h2(id+9.));if(h2(id+5.)>.94)em+=vec3(.75,.62,.4)*.16*max(K,D*.5);if(h2(id+7.)>.9)em*=.12;}}
  else if(m<15.5)em=LAMP;
  else if(m<16.5)em=vec3(2.2,.13,.06)*mix(.3,1.,max(K,D));
  else if(m<17.5){vec2 u=vec2(abs(n.y)>.7?p.x:(abs(n.x)>.6?p.z:p.x),abs(n.y)>.7?p.z:p.y)*vec2(3.6,9.);u.x+=.5*mod(floor(u.y),2.);vec2 f=fract(u);float j=smoothstep(0.,.08,f.x)*smoothstep(0.,.16,f.y);al=mix(vec3(.05,.045,.04),vec3(.125,.075,.05)*(.45+.9*h2(floor(u))),j)*(.5+.9*f3(p*1.5));}
  else if(m<18.5){vec2 u=vec2(abs(n.x)>.6?p.z:p.x,abs(n.y)>.7?p.z:p.y)/1.2;vec2 f=fract(u);float j=step(.02,f.x)*step(.02,f.y);al=vec3(.25,.275,.27)*mix(.4,1.,j)*(.6+.6*f3(p*vec3(1.5,.5,1.5)));if(n.y>.7){wet=.55*j;al*=.35;}}
  else if(m<19.5)al=vec3(.055,.045,.036)*(.5+.8*f3(p*vec3(6.,.8,6.)));
  else {al=vec3(.01,.012,.013);em=sky(reflect(rd,n))*.22;}
  float a=ao(p,n,m<1.5?GS:m>7.5&&m<8.5?.45:m>12.5&&m<13.5?.55:m>11.5&&m<12.5?.8:m>4.5&&m<7.5?.8:1.);
#ifndef INDOOR
  if(m<8.5||(m>9.5&&m<10.5)||(m>11.5&&m<13.5)||m>18.5){float s=SN*smoothstep(.35,.75,n.y+(f3(p*1.4)-.5)*.5);if(m>7.5&&m<8.5)s=SN*smoothstep(.0,.8,n.y+(n3(p*2.)-.5)*.9)*.75;if(m<1.5)s*=1.-.55*smoothstep(.62,.5,f2(p.xz*vec2(1.1,.25)+3.))*(1.-rough(p.xz));al=mix(al,vec3(.4,.43,.46)*(.8+.3*g),s);}
#endif
  vec3 L=al*(sky(normalize(vec3(n.x,abs(n.y)+.25,n.z)))*1.9*(.5+.5*n.y)+mix(.03,.004,K))*a;
#ifndef NOSUN
  float dif=max(dot(n,SUN),0.);if(dif>0.)L+=al*mix(mix(vec3(1.05,.95,.8),vec3(1.5,.62,.24),D),vec3(.10,.15,.23),K)*SUNI*dif*shd(p+n*.05,SUN,60.)*.9;
#endif
  for(int i=Z;i<NL;i++){vec3 l=lp(i)-p;float q=dot(l,l),k=max(dot(n,l)/sqrt(q),0.);vec3 c=lc(i);if(k>0.&&max(c.x,max(c.y,c.z))/q>.0004)L+=al*c*k*34./(q+2.)*shd(p+n*.05,l/sqrt(q),sqrt(q)-LM);}
  return L+em;}
vec3 air(vec3 o,vec3 d,float t,vec3 c,float j){float mx=min(t,240.),T=1.,p0=0.;vec3 s=vec3(0);const int N=54;for(int i=Z;i<N;i++){float f=(float(i)+j)/float(N),x=mx*f*f,dt=x-p0;p0=x;vec3 p=o+d*x;float a=exp(-fogd(p)*dt);
#ifdef INDOOR
  vec3 l=AMB*.9;
#ifdef RAYS
  l+=mix(mix(vec3(1.,.95,.82),vec3(1.4,.62,.25),D),vec3(.07,.11,.18),K)*RAYS*shd(p,SUN,40.);
#endif
#else
  vec3 l=mix(vec3(.10,.115,.113),vec3(.21,.225,.215),smoothstep(0.,26.,p.y)*.6+.1)*(1.+SN*.3);l=tint(l)+mix(mix(vec3(.144,.13,.1),vec3(.34,.145,.05),D),vec3(.018,.026,.036),K)*pow(max(dot(d,SUN),0.),6.);
#endif
  for(int k=Z;k<NL;k++){vec3 q=lp(k)-p;l+=lc(k)*GLOW/(dot(q,q)+1.6);}l+=extra(p);s+=T*(1.-a)*l;T*=a;}return c*T+s;}
void main(){vec2 fc=gl_FragCoord.xy;float sd=h2(fc+F*17.3);vec2 jj=vec2(h2(fc+F*3.1),h2(fc*1.3+F*7.7))-.5,uv=(fc+jj-.5*R)/R.y;
  vec3 ro=RO,fw=normalize(LOOK),rt=normalize(cross(vec3(0,1,0),fw)),up=cross(fw,rt),rd=normalize(fw*FOC+rt*uv.x+up*uv.y);
  vec3 o=ro,d=rd,c=vec3(0),mul=vec3(1);float first=340.;
  for(int b=Z;b<2;b++){vec2 h=march(o,d,b==0?340.:170.);vec3 q,p=o+d*h.x;float wet=0.;if(b==0)first=h.x;
    if(h.y<.5){
#ifdef INDOOR
    q=SKYC;
#else
    q=sky(d);
#endif
    }else q=shade(p,d,h.x,h.y,wet);
#ifdef INDOOR
    if(b==1)q=mix(q,AMB,1.-exp(-h.x*.02));
#else
    if(b==1)q=mix(q,tint(vec3(.13,.145,.14)),1.-exp(-h.x*.008));
#endif
    if(b==1)wet=0.;float w=h.y>10.5&&h.y<11.5?RIP:.035;vec3 n=normalize(vec3((f2(p.xz*vec2(3.,7.))-.5)*w,1,(f2(p.xz*vec2(3.,7.)+4.)-.5)*w));
    float k=wet*(.05+.95*pow(1.-max(dot(-d,n),0.),4.));c+=mul*q*(1.-k);mul*=k;if(k<.01)break;o=p+n*.03;d=reflect(d,n);}
  c=air(ro,rd,first,c,sd);O=vec4(min(c,vec3(5.)),1.);}
