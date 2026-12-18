#version 120
// All art coordinates are top-down. The first FBO is bottom-up in GL.
uniform sampler2D field, relief, grove, reflection, visitors, bolt, starMap, shore;
uniform vec4 overlayRect, traffic;
uniform vec4 sun, moon, air, season, conditions, clock, screen, squall, starlight, starGrid, pole, center, fishing, tug, floatPaint, swing, blank;
#define gustPower squall.x
#define strikeX squall.z
#define day sun.w
#define cover air.x
#define dawn air.z
#define wind air.w
#define rain conditions.x
#define fog conditions.y
#define storm conditions.z
#define originalLake (squall.w<.5)
#define wideRiver (squall.w>.5 && squall.w<1.5)
#define brook (squall.w>1.5 && squall.w<2.5)
#define sea (squall.w>2.5)
#define time clock.x
#define drift clock.y
#define aspect clock.w
const float horizon = .53;
const float line = 732.0/1152.0;
float warmth, lunar, shade, flash;
vec3 mist, amber;
float sat(float a) {return clamp(a,0.0,1.0);}
float n(vec2 p) {return texture2D(field,p).r;}
float hash(vec2 p) {return fract(52.982*fract(dot(p,vec2(.06711056,.00583715))));}
float spot(float d,float r) {return exp2(-d*d/(r*r));}
float radius(vec2 v) {return length(v*vec2(aspect,1.));}
float gleam(vec2 p, vec2 c, float r) {return spot(radius(p-c),r);}
vec3 blend(vec3 base,vec3 light) {return 1.-(1.-base)*(1.-light);}
float skyCover(vec2 p) {
    return smoothstep(.36,.70, n(vec2(p.x*.53-drift*.0022,p.y*.21))+.15*cover);
}

// Light shafts sample cloud density at the point along the ray that
// intersects the lower cloud deck. Forward scattering fades with distance.
float shafts(vec2 p) {
    float h=p.y-sun.y;
    float x=(p.x-sun.x)/max(.095,h+.11);
    float a=n(vec2(.48+.095*x-drift*.0016,.26));
    float b=n(vec2(.64+.308*x-drift*.002,.43));
    return smoothstep(.35,.75,a*.73+b*.27)*smoothstep(0.,.19,h)*
        spot(x,.99)*(1.-smoothstep(.34,.65,h))*sun.z*(.53+cover);
}

vec3 starLight(vec2 p) {
    // Invert the catalogue projection and trace back to its sample instant.
    vec2 q=vec2((p.x-.5)*aspect,188./420.-p.y)/1.04;
    float r=dot(q,q);
    vec3 dir=vec3(r-1.,2.*q)/(1.+r);
    dir+=pole.w*cross(vec3(starlight.z,0.,starlight.w),dir);
    vec2 uv=vec2(.5,188./420.)+vec2(1./aspect,-1.)*dir.yz*(1.04/(1.-dir.x));
    vec2 tex=vec2(uv.x,uv.y*starlight.y);
    vec4 s=texture2D(starMap,tex);
    vec3 light=s.rgb;
    if(any(greaterThan(light,vec3(0.)))) {
        // Sample the identifier at a texel centre only where a star contributes.
        vec2 dims=starGrid.xy;
        float seed=texture2D(starMap,(floor(tex*dims)+.5)/dims).a*255.;
        float phase=seed*2.39996;
        float rate=.64+1.73*fract(seed*.754877);
        float irregular=sin(time*rate+phase)+.53*sin(time*(rate*2.63+.37)-phase*2.1);
        float shimmer=(.063+.12*smoothstep(.04,.41,p.y))*(.6+.4*fract(seed*.317));
        light*=1.+shimmer*irregular;
    }
    // Faint, broken galactic glow. Only the direction is astronomical.
    float latitude=dot(dir,pole.xyz);
    if(p.y<.45 && abs(latitude)<.54 && lunar<.93) {
        float core=dot(dir,center.xyz);
        float along=dot(dir,cross(pole.xyz,center.xyz));
        vec2 u=vec2(along+.31*core,latitude)*.56;
        float haze=n(u+.23), grain=n(3.8*u+.18*haze);
        float patch=.58*haze+.27*grain+.15*n(10.4*u+.58);
        float lane=latitude+.128*(patch-.5);
        float glow=spot(lane,.18)*(.26+.74*smoothstep(-.79,1.,core));
        glow*=smoothstep(.15,.76,patch)*(1.-.74*spot(lane-.024,.036));
        glow*=starlight.x*(1.-smoothstep(.0,.93,lunar))*(1.-smoothstep(.3,.45,p.y));
        light+=mix(vec3(.066,.092,.15),vec3(.2,.165,.162),smoothstep(.48,1.,core))*glow;
    }
    return light;
}

// A low turbulent shelf, a lighter opening above the ridges, and
// long wind-sheared curtains of rain between them.
vec3 stormCloud(vec2 p, vec3 back, float density) {
    vec2 uv=vec2(.82*p.x-drift*.0037,1.72*p.y+time*.0019);
    float roll=n(uv+.17);
    float folds=n(uv*2.36+roll*.18+vec2(-time*.002,.27));
    float tatters=n(uv*6.8+folds*.13);
    float layer=.49*roll+.30*folds+.14*tatters+.07*density;
    float base=.238+.033*gustPower+.35*(layer-.5)+.086*(density-.5);
    float h=p.y-base;
    float lip=spot(h+.008,.027);
    float thick=smoothstep(-.16,.04,-h+.36*(layer-.5));
    vec3 dark=mix(vec3(.029,.048,.084),vec3(.075,.119,.19),day);
    vec3 slate=mix(vec3(.085,.122,.192),vec3(.36,.439,.535),day);
    vec3 shelf=mix(slate,dark,thick);
    shelf+=vec3(.131,.157,.18)*(.3+.7*day)*(.61-folds+.5*(.5-tatters));
    shelf+=vec3(.071,.084,.103)*lip*(.29+.71*day);
    vec3 openSky=mix(back*vec3(.69,.76,.83),slate,.29);
    vec3 col=mix(shelf,openSky,smoothstep(-.014,.072,h));
    float wisps=smoothstep(.41,.66,folds+.16*(tatters-.5))*spot(h-.055,.033);
    col=mix(col,dark,.47*wisps);
    return col;
}

vec3 atmosphere(vec2 p) {
    float v=smoothstep(-.08,.57,p.y);
    vec3 zenith=mix(vec3(.022,.050,.131),vec3(.105,.444,.736),day);
    zenith=mix(zenith,vec3(.211,.213,.428),warmth*.84);
    zenith=mix(zenith,mix(vec3(.045,.073,.136),vec3(.29,.403,.524),day),cover);
    vec3 middle=mix(zenith,mist,.52);
    middle=mix(middle,vec3(.428,.743,.898),day*(1.-warmth)*(1.-cover));
    middle=mix(middle,vec3(.947,.502,.461),warmth*.91);
    vec3 col=mix(mix(zenith,middle,smoothstep(.0,.34,p.y)),mist,smoothstep(.27,.52,p.y));
    float ds=radius((p-sun.xy)*vec2(1.,horizon/line));
    vec2 dm=(p-moon.xy)*vec2(aspect,horizon/line);
    float rm=length(dm);
    float dark=(1.-smoothstep(.01,.41,day))*(1.-cover);
    if(dark>.01) {
        float veil=n(p*vec2(.62,.35)+.36);
        col+=vec3(.064,.085,.146)*smoothstep(.42,.79,veil)*dark;
        if(starlight.x>0.) col+=starLight(p);
        // A single short meteor at irregular intervals in a clear sky.
        float seed=starGrid.z, age=starGrid.w;
        if(age>0. && age<1.55) {
            vec2 delta=p-vec2(.56+seed*.31-.21*age,.042+.114*age);
            float crossTrack=abs(delta.y+delta.x*.543);
            float head=spot(crossTrack,.0012)*spot(delta.x,.072)*smoothstep(-.004,0.,delta.x);
            col+=vec3(.72,.88,1.)*(head+gleam(delta,vec2(0.),.004))*dark*sin(age*2.02);
        }
    }
    col+=vec3(.27,.47,.83)*lunar*(spot(rm,.137)*.32+spot(rm,.051)*.46);
    if(rm<.0245) {
        vec2 q=dm/.023;
        float x=dot(q,vec2(cos(conditions.w),sin(conditions.w)));
        float y=dot(q,vec2(-sin(conditions.w),cos(conditions.w)));
        float edge=(1.-2.*moon.w)*sqrt(max(0.,1.-y*y));
        float bright=smoothstep(edge-.04,edge+.04,x);
        vec3 ivory=vec3(1.,.968,.836)*(.95+.09*n(q*.45));
        col=mix(col,mix(mix(col,vec3(.118,.178,.27),.61),ivory,bright),moon.z*(1.-smoothstep(.965,1.025,length(q))));
    }
    col=blend(col,amber*(.54*spot(ds,.324)+.39*spot(ds,.083))*sun.z);
    col+=vec3(.094,.078,.031)*spot(ds,.052)*sun.z;
    col=mix(col,vec3(1.,.997,.899),sun.z*(1.-smoothstep(.025,.027,ds)));

    // Separate high cirrus and low cumulus. Self-shadow comes from
    // sampling the same density toward the sun, with a warm rim at dusk.
    vec2 u=vec2(p.x*.55-drift*.00064,p.y*(.56+p.y*.75)+.33);
    float cirrus=smoothstep(.49,.82,n(u*vec2(1.,2.8))+.102*(n(u*5.)-.5));
    col=mix(col,mix(mist,vec3(1.,.74,.57),warmth),cirrus*(.08+.33*day));
    vec2 a=vec2(.21+p.x*.51-drift*.0018, .41+p.y*(.57+p.y*1.68));
    vec2 detail=vec2(.7,-.26)*time*.00081;
    a+=.026*vec2(n(a*1.9+detail)-.5,n(a*2.7+.31-detail)-.5);
    float density=.68*n(a)+.21*n(a*3.4+detail)+.11*n(a*9.0-detail);
    float edge=.586-.333*cover;
    float mass=smoothstep(edge-.053,edge+.088,density);
    vec2 toward=normalize((sun.xy-p)+.0001)*vec2(.011,.036);
    float bump=n(a+toward)-n(a);
    float silver=(1.-smoothstep(.031,.123,abs(density-edge)))*(.24+.51*spot(ds,.38));
    vec3 base=mix(vec3(.104,.154,.258),vec3(.909,.931,.928),day);
    base=mix(base,mix(vec3(.054,.085,.157),vec3(.46,.564,.655),day),cover*.92);
    base=mix(base,vec3(.613,.334,.456),warmth*.94);
    base+=vec3(.36,.30,.26)*(.49-density-bump*.88)*(.31+.9*day);
    base+=mix(vec3(.29,.283,.238),vec3(.64,.391,.14),warmth)*silver*day*(1.-cover*.69);
    base+=vec3(.322,.196,.114)*warmth*spot(ds,.49);

    mass*=1.-smoothstep(.22,.53,p.y)*.91;
    col=mix(col,base,mass*(.78+.22*cover)*(1.-.28*sun.z*spot(ds,.043)));
    col=mix(col,vec3(1.,.987,.829),sun.z*(1.-smoothstep(.023,.026,ds))*.87);
    if(storm>.5) col=stormCloud(p,col,density);
    return col;
}

vec3 mountain(vec2 p,vec3 r) {
    float depth=r.r;
    float facing=(r.g-.5)*2.;
    float erosion=r.b-.46;
    float side=clamp((sun.x-.5)*3.,-1.,1.);
    float slope=facing*side;
    float exposure=smoothstep(-.67,.68,slope+erosion*1.4+.06);
    float patch=n(p*vec2(1.4,1.8));
    vec3 distant=mix(vec3(.091,.168,.293),vec3(.28,.471,.618),day);
    vec3 near=mix(vec3(.026,.098,.156),vec3(.048,.258,.239),day);
    near=mix(near,vec3(.287,.412,.307),season.x*day*.62);
    near=mix(near,vec3(.592,.263,.095),season.y*day*smoothstep(.27,.75,patch));
    near=mix(near,vec3(.197,.287,.339),day*season.z);
    vec3 color=mix(distant,near,smoothstep(.19,.88,depth));
    color=mix(color,mix(vec3(.551,.302,.419),vec3(.126,.126,.241),depth),warmth*.88);
    float crag=1.-smoothstep(.3,.73,depth);
    float diffuse=day*(1.-.71*cover)*(1.-.42*shade);
    float albedo=(.051+.145*crag)*(exposure-.28)+erosion*.201;
    color+=mix(vec3(.86,.98,.82),vec3(1.05,.59,.311),warmth)*albedo*diffuse;
    color+=vec3(.122,.173,.249)*lunar*max(0.,facing*(moon.x-.5)*1.9)*crag;
    float snowline=.318+.218*season.w+.04*season.z;
    float ice=smoothstep(-.024,.012,snowline-p.y+.087*(patch-.5)+.122*erosion+.039*slope);
    ice*=sat(.74*season.w+.41*season.z+.17*crag);
    vec3 snow=mix(vec3(.187,.258,.415),vec3(.692,.804,.899),day)+.17*exposure*day;
    color=mix(color,snow,ice);
    float valley=smoothstep(.0,.13,p.y-.344-depth*.282);
    float vapour=n(vec2(.8*p.x-drift*.0011,p.y*3.6+.23*depth));
    float bank=spot(p.y-.586+.086*(vapour-.47)+.063*patch,.058)*smoothstep(.29,.72,vapour);
    float haze=.61*pow(1.-depth,1.54)+.175*valley+.036*cover;
    haze+=bank*(.18+.41*dawn+.34*rain+.61*fog);
    color=mix(color,mist,sat(haze));
    color+=amber*spot(radius(p-sun.xy),.243)*(.24+.13*warmth)*sun.z*(1.-depth);
    return color;
}

vec3 forest(vec2 p,vec4 wood,vec3 back,float closeUp) {
    vec3 c=wood.rgb/max(wood.a,.001);
    float leaf=smoothstep(.50,.95,c.r/max(.02,c.g))*(1.-smoothstep(.49,.78,c.b/max(.02,c.g)));
    float golden=n(p*vec2(3.3,4.8));
    vec3 autumn=mix(vec3(.54,.104,.065),vec3(1.,.654,.106),smoothstep(.29,.74,golden));
    c=mix(c,autumn*(.41+1.03*c.g),leaf*season.y);
    c=mix(c,c*vec3(1.11,1.30,.94)+vec3(.063,.09,.022),season.x*leaf);
    c=mix(c,vec3(.7,.94,1.18)*dot(c,vec3(.19,.56,.25)),.66*season.z);
    float border=texture2D(grove,p-vec2(.001,.003)).g;
    float cap=smoothstep(.026,.141,wood.g-border+(.44-golden)*.208);
    c=mix(c,vec3(.81,.885,.934),sat(cap+.10*closeUp)*season.w);
    vec3 light=mix(vec3(.095,.205,.348)+lunar*.16,vec3(1.,1.03,.972),day);
    light=mix(light,vec3(.99,.572,.45),warmth*.64);
    c=c*light*(1.-.22*shade)+vec3(.011,.023,.052)*(1.-day);
    c+=amber*cap*sun.z*day*.072;
    if(closeUp>.5) c*=.88+.23*golden-.112*shade;
    if(storm>.5) {
        c*=mix(vec3(.87,.9,.96),vec3(.55,.64,.77),day);
        float rim=.16+.63*cap+sat(wood.g*1.8);
        c+=vec3(.24,.36,.51)*flash*rim*(.18+.82*spot(p.x-strikeX,.33));
    }
    if(closeUp<.5) {
        float lit=smoothstep(.64,.86,wood.r)*(1.-smoothstep(.098,.365,wood.b));
        c=mix(c,vec3(.048,.057,.09),lit);
        c=mix(c,mist,.135+.12*rain+.25*fog);
    }
    return mix(back,c,wood.a);
}

float smoke(vec2 p,float x) {
    float h=.607-p.y;
    float plume=x+h*(.16+.24*wind)+h*.108*sin(h*107.-time*1.23);
    float steam=n(vec2(p.x*3.5+time*.003,p.y*3.3+time*.019));
    return smoothstep(-.002,.009,h)*(1.-smoothstep(.014,.078,h))*
        spot(p.x-plume,.0016+.145*max(0.,h))*steam;
}

vec3 heightMap(vec2 p) {
    if(!originalLake) return vec3(texture2D(grove,vec2(p.x,p.y*horizon/line)).a);
    return texture2D(relief,vec2(p.x,(p.y-.635)*1.21+.635)).rgb;
}
// Baked 2D radiance at the actual window positions. The two strips
// hold six different groups of rooms, each with a slow evening fade.
vec3 windowLight(vec2 p) {
    vec2 uv=p-vec2(0.,688./1152.);
    vec3 a=texture2D(grove,uv).rgb;
    vec3 b=texture2D(grove,uv+vec2(0.,64./1152.)).rgb;
    vec3 first=smoothstep(vec3(-.89),vec3(-.57),sin(time*vec3(.028,.036,.024)+vec3(.6,2.4,4.2)));
    vec3 second=smoothstep(vec3(-.87),vec3(-.54),sin(time*vec3(.033,.022,.041)+vec3(3.4,1.5,5.3)));
    float gold=dot(a,first);
    float ivory=dot(b,second);
    return (gold*vec3(1.,.58,.20)+ivory*vec3(1.,.76,.41))*(1.-smoothstep(.13,.72,day));
}

// The panorama has straight screen coordinates. The sky uses the
// original projection so changing scenery never moves the sun or moon.
vec3 panorama(vec2 uv,vec3 sky) {
    vec4 art=texture2D(grove,uv);
    vec3 albedo=art.rgb/max(.001,art.a);
    float leaf=smoothstep(.036,.125,albedo.g-albedo.b)*smoothstep(-.02,.065,albedo.g-albedo.r);
    float value=dot(albedo,vec3(.25,.62,.13));
    float patch=n(uv*vec2(4.2,6.));
    albedo=mix(albedo,albedo*vec3(1.14,1.26,.92)+vec3(.025,.046,.02),leaf*season.x);
    vec3 fall=mix(vec3(1.36,.52,.25),vec3(1.72,1.05,.30),smoothstep(.27,.73,patch));
    albedo=mix(albedo,value*fall,leaf*season.y);
    albedo=mix(albedo,value*vec3(.91,1.04,1.12),season.z*.63);
    float rim=value-texture2D(grove,uv-vec2(.0008,.0022)).g;
    float dust=smoothstep(-.018,.12,rim+.19*(patch-.54))*(.18+.82*leaf);
    albedo=mix(albedo,vec3(.78,.85,.88)+.11*value,season.w*dust);
    vec3 sunlit=mix(vec3(1.06,1.06,1.),vec3(1.24,.7,.44),warmth);
    vec3 light=mix(vec3(.091,.172,.292)+lunar*vec3(.13,.18,.26),sunlit,day);
    vec3 land=albedo*light*(1.-day*(.23*cover+.16*shade+.31*storm));
    land+=vec3(.009,.024,.05)*(1.-day);
    land+=vec3(.47,.65,.87)*flash*(.12+.78*value)*spot(uv.x-strikeX,.42);
    float haze=smoothstep(.28,.78,value);
    land=mix(land,mist,.045+.17*haze+fog*.18+rain*.053);
    land+=amber*sun.z*.18*haze*gleam(uv,vec2(sun.x,sun.y*horizon/line),.255);
    float night=1.-smoothstep(.08,.69,day);
    if(wideRiver && night>0.) {
        // Use the painted window cores, before autumn and snow tinting.
        float lit=smoothstep(.56,.87,art.r)*smoothstep(.11,.32,art.r-art.b);
        land+=vec3(1.,.61,.21)*lit*night*(.87+.13*sin(uv.x*117.+time*.25));
    }
    vec3 c=mix(sky,land,art.a);
    if(sea && night>0.) {
        vec2 lamp=vec2(334.,349.)/vec2(2048.,1152.);
        float sweep=.5+.5*cos(time*.87);
        float beam=pow(sweep,9.);
        vec2 v=uv-lamp;
        float cone=spot(v.y+.048*v.x,.002+.054*abs(v.x))*smoothstep(.0,.017,v.x);
        c+=vec3(1.,.837,.52)*night*((.35+beam)*gleam(uv,lamp,.008)
            +(.09+.37*beam)*gleam(uv,lamp,.039)
            +(.05+.115*fog)*cone*spot(v.x,.29)*sweep);
    }
    return c;
}

vec3 distantView(vec2 p) {
    vec3 r=originalLake ? heightMap(p) : vec3(0.);
    vec3 c;
    if(r.r<.027) c=atmosphere(p);
    else c=mountain(p,r);
    if(storm>.5) {
        if(r.r>=.027) {
            c*=mix(vec3(.8,.85,.94),vec3(.50,.60,.72),day);
            float crag=sat(.44+1.1*(r.g-.5)*clamp((strikeX-p.x)*6.,-1.,1.)+.67*(r.b-.46));
            c+=vec3(.33,.46,.69)*flash*(.24+.76*crag)*spot(p.x-strikeX,.28)*(1.-.66*r.r);
        }
        vec2 u=vec2((p.x-p.y*.238)*1.21-drift*.004,p.y*.29-time*.009);
        float band=n(u+.51);
        float veil=smoothstep(.38,.71,.76*band+.24*n(u*vec2(7.,1.6)));
        float curtain=veil*smoothstep(.198,.39,p.y)*(1.-smoothstep(.54,.64,p.y));
        c=mix(c,mist,curtain*(.26+.31*gustPower)*(1.-.5*r.r));
        if(flash>.002 && r.r<.027) {
            vec2 uv=vec2(.5+(p.x-strikeX)*(2048./768.),p.y*2.);
            float channel=texture2D(bolt,uv).a*smoothstep(.09,.18,p.y)*(1.-smoothstep(.47,.5,p.y));
            vec3 cold=vec3(.58,.73,1.);
            float glow=gleam(p,vec2(strikeX,.19),.237)*(.46+.52*band);
            c+=flash*(cold*(.56*glow+.27*gleam(p,vec2(strikeX,.145),.085))
                     +vec3(1.05,1.13,1.24)*channel);
        }
    }
    if(!originalLake) c=panorama(vec2(p.x,p.y*horizon/line),c);
    if(originalLake && p.y>.48) {
        float haze=n(vec2(p.x*.62-drift*.0014,p.y*5.4));
        c=mix(c,mist,spot(p.y-.596+.057*(haze-.5),.024)*haze*(.17+.65*dawn+.32*rain+fog*.42));
        c=mix(c,mix(vec3(.46,.57,.68),vec3(.98,.94,.89),day),
              (smoke(p,.210)+smoke(p,.726)+smoke(p,.804))*.51*(1.-.85*storm));
        vec4 wood=texture2D(grove,p);
        if(wood.a>0.) c=forest(p,wood,c,0.);
    }
    c+=vec3(1.,.872,.606)*shafts(p)*.198;
    if(originalLake && p.y>.60 && day<.72) c+=windowLight(p);
    c=mix(c,mist,.06*rain+fog*.47+season.w*.06);
    return c;
}

vec3 mirrored(vec2 p) {return texture2D(reflection,vec2(p.x,1.-p.y)).rgb;}
// Downstream foam starts at the sides of each obstacle. The channel
// runs across the screen, so y distances are foreshortened.
// Keep moving lights in the full-rate pass so the distant sky stays cached.
vec3 car(vec3 c,vec2 pixel,float x,float dir) {
    if(abs(pixel.x-x)>23.) return c;
    float k=.24+.00168*(x-946.);
    vec2 v=vec2((pixel.x-x)*dir,pixel.y-606.)/k;
    v.y+=61.+.10248*v.x*dir;
    float roof=1.-smoothstep(2.,4.,abs(v.x+.6));
    float shape=(1.-smoothstep(5.,6.,abs(v.x)))*(1.-smoothstep(1.,1.7,abs(v.y+1.6+roof*.6)-roof*.6));
    vec3 paint=dir>0. ? vec3(.58,.59,.52) : vec3(.22,.31,.36);
    c=mix(c,paint*(.13+.84*day)*(1.-.54*roof*step(v.y,-2.5)),shape);
    float light=length(v-vec2(4.9,-1.8));
    vec3 lamp=dir>0. ? vec3(1.,.86,.59) : vec3(1.,.18,.04);
    return c+lamp*(spot(light,1.1)+.19*spot(light,3.6))*(1.-.89*day);
}
float wakeAt(vec2 v,float width,float run,float slope) {
    float t=v.x/run;
    if(t<0. || t>1.) return 0.;
    float y=abs(v.y-slope*v.x);
    float wave=width*(1.+.86*t)+1.8*sin(v.x*.16-time*3.);
    return (1.-t)*(1.-t)*spot(y-wave,1.6+3.*t);
}
// A rock diverts the passing ripples around its shoulders. Behind
// it, two counter-rotating patches break up the reflected image.
vec2 bendFrame(vec2 v) {
    return vec2(dot(v,vec2(.42,.9075)),dot(v,vec2(-.9075,.42)));
}
vec2 rockFlow(vec2 v) {
    if(abs(v.y)>2. || v.x< -1.9 || v.x>3.2) return vec2(0.);
    float weight=1.-smoothstep(1.,2.,abs(v.y));
    float split=weight*exp2(-1.25*v.x*v.x);
    float lee=weight*spot(v.x-1.36,.84)*smoothstep(.12,.68,v.x)
                      *(1.-smoothstep(2.3,3.2,v.x));
    float turn=time*2.6+v.x*2.4-abs(v.y);
    return vec2(-lee*sin(turn),v.y*(lee*cos(turn)-split));
}
// Projected distance along the stream is x + .8*y relative to the
// arch. The tangent rotates from facing the camera to flowing right.
// See Motion.StreamPoint for the matching floating debris path.
float channelY(float s) {
    float r=max(0.,1.-max(0.,s)/.36);
    return .54+min(s,0.)*1.25+.15*(1.-r*r*r)-.017*smoothstep(.52,.81,s);
}
vec2 streamVelocity(float s) {
    float r=clamp(1.-s/.36,0.,1.);
    float k=clamp((s-.52)/.29,0.,1.);
    float dy=1.25*r*r-(.017*6./.29)*k*(1.-k);
    return vec2(1.-.8*dy,dy);
}
// Backtrace in two overlapping phases to avoid stretching the highlights
// around the bend or snapping the texture at the end of each cycle.
vec3 advect(vec2 uv,vec2 speed,float phase) {
    float second=fract(phase+.5);
    return mix(texture2D(field,uv-phase*speed).rgb,
               texture2D(field,uv-second*speed).rgb,abs(2.*phase-1.));
}
vec3 water(vec2 p,float edge) {
    float d=(p.y-horizon)*.765;
    if(brook) d=max(0.,(p.y-.486)*.765);
    float f=sqrt(max(0.,d));
    vec2 q=vec2(p.x*.62,3.2*log(1.+6.*d));
    // Side-on river cameras. Both bands follow the same current.
    // Wind adds mild cross ripples without reversing either band.
    vec2 smallDrift=vec2(-drift*.011,time*.024);
    vec2 largeDrift=-vec2(time*.006,time*.011);
    float distanceAlong=p.x-.19+.8*(p.y-.54);
    if(wideRiver) {
        q.y=3.2*log(1.+6.*(d+.035*p.x*.765));
        q.x=p.x*.63+.018*time+.013*sin(q.y*4.+time*.66);
        // Accelerate around the upstream shoulder, then break up in the lee.
        if(p.y<.67 && p.x>.52) {
            vec2 pos=p*vec2(2048.,1152.);
            vec2 lee=pos.x<1540. ? (vec2(1325.,650.)-pos)/vec2(34.,10.)
                                : (vec2(1928.,702.)-pos)/vec2(70.,19.);
            q+=rockFlow(lee)*vec2(.012,.056);
        }
        smallDrift=vec2(.018*time*.032,-.003*sin(drift*.45));
        largeDrift=vec2(0.,.002*sin(time*.38));
    }
    vec2 divert=vec2(0.);
    if(brook && p.y>.63 && p.y<.81) {
        vec2 xy=p*vec2(2048.,1152.);
        if(xy.x<500.) {
            vec2 local=rockFlow(bendFrame(xy-vec2(265.,766.))/vec2(15.,28.));
            divert=vec2(.42*local.x-.9075*local.y,.9075*local.x+.42*local.y);
        }
        else if(xy.x<925.) divert=rockFlow((xy-vec2(641.,832.))/vec2(54.,19.));
        else if(xy.x>1100.) divert=rockFlow((xy-vec2(1264.,882.))/vec2(35.,14.));

    }
    vec3 a,b;
    if(brook) {
        vec2 velocity=streamVelocity(distanceAlong);
        vec2 uv=vec2(p.x,3.6*p.y)+divert*vec2(.025,.072);
        vec2 stepUV=velocity*vec2(1.,3.6)*(.0384*2.);
        a=advect(uv*vec2(.38,.49),stepUV*vec2(.38,.49),fract(time*.5));
        b=advect(uv*vec2(.19,.25),stepUV*vec2(.19,.25),fract(time*.5+.28));
    } else {
        a=texture2D(field,q*(wideRiver ? vec2(.42,.27) : vec2(.31,.19))+smallDrift).rgb;
        b=texture2D(field,q*vec2(.16,.074)+largeDrift).rgb;
    }
    float slope=(a.g*.32+b.b*.31+a.r*.67+b.r*.65-.977);
    float wave=(.61+wind*.35+.49*rain)*smoothstep(0.,.037,d);
    float crest=0.;
    if(sea) {
        vec2 swellUV=vec2(p.x*.48,q.y*.21-time*.032);
        float swell=sin(q.y*19.-time*2.26+6.*n(swellUV)+p.x*4.);
        float crossWave=sin(q.y*28.+time*.84+9.*n(swellUV*1.71)+p.x*13.);
        slope+=.14*swell+.071*crossWave;
        wave*=1.38;
        crest=smoothstep(.18,.44,slope+.26*(a.b-.5))*smoothstep(.013,.14,d);
    }
    if(brook) wave*=.86*smoothstep(0.,.05,p.y-edge);
    if(wideRiver) {
        float textureWeight=smoothstep(.0,.033,p.y-edge);
        float fine=a.b-.5;
        slope+=fine*.21*textureWeight;
        wave*=1.13;
    }
    float chop=0.;
    if(storm>.5) {
        vec2 swell=vec2(q.x*.55-time*.015,q.y*.083-time*.024);
        vec3 fine=texture2D(field,swell*vec2(1.52,2.3)+vec2(-time*.026,time*.043)).rgb;
        chop=.56*(fine.g-.5)+.28*(fine.b-.5)+.48*(n(swell)-.5);
        slope+=chop*(.42+.35*gustPower);
        wave= (1.82+.67*gustPower)*smoothstep(.0,.028,d);
    }
    float offset=slope*wave*(.012+.127*f);
    float reflectedY=min(line-.0008,line-1.43*d+offset);
    if(!originalLake) {
        float depth=p.y-edge;
        // The two bridge footings step out of the far waterline. Fade
        // their local reflection planes into the channel before open water.
        float plane=edge;
        if(brook) {
            // Both stretches meet under one arch. Project its reflection
            // from the footings, independent of the bank behind them.
            float arch=1.-smoothstep(.274,.38,p.x);
            plane=mix(edge,.523,arch);
        }
        if(wideRiver && p.x>.585 && p.y<.768) {
            // A tower reflects from its footing. Feather the sides as the
            // reflection moves away from the cap to avoid vertical cutoffs.
            vec2 pier=p.x<.78 ? vec2(1325.,650.) : vec2(1928.,702.);
            float radius=p.x<.78 ? 30. : 64.;
            float dx=abs(p.x*2048.-pier.x+12.*(a.g-.5)+8.*(b.b-.5));
            float feather=1.-smoothstep(radius*.67,radius*1.32,dx);
            float contact=smoothstep(0.,.025,p.y-pier.y/1152.);
            float footprint=mix(edge,mix(611.,pier.y,feather)/1152.,contact);
            plane=mix(footprint,611./1152.,smoothstep(.615,.768,p.y));
        }
        float y=plane-.94*(p.y-plane)+offset*smoothstep(.0,.031,depth);
        reflectedY=min(edge-.001,y);
        if(brook) reflectedY=mix(reflectedY,y,1.-smoothstep(.274,.38,p.x));
    }
    vec2 uv=vec2(p.x+(.002+.009*d)*(b.g-.5)*wave,reflectedY);
    vec2 blur=vec2(.0012,.004)*wave;
    if(wideRiver && p.x>.46) {
        float mask=smoothstep(.46,.6,p.x)*smoothstep(.002,.041,p.y-edge);
        float breakup=(a.b-.5)*.012+(b.r-.5)*.009;
        uv.x+=mask*breakup;
        blur+=mask*vec2(.002+abs(breakup)*.28,.006);
    }
    vec3 ref=mirrored(uv);
    ref=(ref*2.+mirrored(uv+blur)+mirrored(uv-blur))*.25;
    // Short cross-ripples break up the warm highlights at the far bank.
    if(day<.72 && d<.026) {
        float ripple=texture2D(field,vec2(p.x*.62-drift*.005,d*19.+time*.041)).b-.5;
        float strength=smoothstep(0.,.005,d)*(1.-smoothstep(.014,.026,d))*(.72+.27*wind);
        vec2 shift=vec2(ripple*.006,.007*(a.b-.5))*strength;
        vec3 scattered=mirrored(uv+shift);
        float warm=smoothstep(.015,.14,max(ref.r-ref.b,scattered.r-scattered.b));
        ref=mix(ref,scattered*(.78+.45*ripple),warm*strength*.76);
    }
    vec3 pool=mix(vec3(.012,.077,.142),vec3(.039,.403,.436),day);
    if(sea) pool=mix(vec3(.008,.052,.126),vec3(.008,.262,.415),day);
    if(brook) pool=mix(vec3(.017,.08,.098),vec3(.097,.39,.30),day);
    if(wideRiver) pool=mix(vec3(.027,.084,.15),vec3(.161,.416,.465),day);
    pool=mix(pool,vec3(.11,.196,.31),.55*warmth);
    pool=mix(pool,mist,.32*cover);
    vec3 c=mix(ref*vec3(.86,.974,1.032),pool,.18+.98*d+.06*rain);
    if(wideRiver) c=mix(c,pool,.39*smoothstep(.49,.67,p.x)*smoothstep(.552,.781,p.y));
    if(sea) {
        float shore=smoothstep(.12,.32,d);
        c=mix(c,pool,.41-.25*shore);
        c+=vec3(.008,.11,.077)*shore*day;
        c+=vec3(.51,.65,.72)*crest*(.13+.71*day);
    }
    if(brook || wideRiver) {
        vec2 pos=p*vec2(2048.,1152.);
        float wake=0.;
        if(brook && pos.y>708. && pos.y<937.) {
            wake=wakeAt(pos-vec2(641.,832.),13.,170.,.033)
                +wakeAt(pos-vec2(711.,845.),7.,84.,.022)
                +wakeAt(pos-vec2(1264.,882.),11.,122.,-.065)
                +wakeAt(bendFrame(pos-vec2(265.,766.)),23.,83.,-.18)
                +wakeAt(pos-vec2(969.,736.),4.,59.,-.018)
                +wakeAt(pos-vec2(1512.,751.),6.,67.,-.039);
        } else if(wideRiver && pos.y<750.) {
            wake=wakeAt(vec2(1300.-pos.x,pos.y-650.),5.,150.,.035)
                +wakeAt(vec2(1871.-pos.x,pos.y-702.),10.,223.,.035)
                    +.54*wakeAt(vec2(1919.-pos.x,pos.y-702.),5.,169.,.035);
            vec2 base=pos.x<1540. ? vec2(1325.,650.) : vec2(1928.,702.);
            float size=pos.x<1540. ? 30. : 64.;
            vec2 v=(pos-base)/size;
            c*=1.-.26*spot(v.y,.16)*(1.-smoothstep(.82,1.38,abs(v.x)));
            wake+=spot(v.x-1.,.14)*spot(v.y,.095);
        }
        vec2 current=q;
        if(brook) {
            float crossStream=1.25*(p.y-channelY(distanceAlong));
            current=vec2(distanceAlong-time*.0384,crossStream*4.)+divert*vec2(.026,.115);
        }
        float streak=n(current*vec2(.49,2.23));
        float broken=smoothstep(.39,.78,a.b*.54+b.g*.46);
        vec3 foamLight=vec3(.76,.9,.85)*(.12+.78*day+.38*flash);
        c+=foamLight*(wake*(.09+.76*broken)+smoothstep(.55,.78,streak)*(.057+.21*broken));
        if(brook) {
            float eddy=n(vec2(current.x*1.72,current.y*.96)+vec2(0.,time*.017));
            float riffle=smoothstep(.48,.78,eddy*.54+streak*.46);
            c=mix(c,vec3(.105,.386,.333)*(.15+.85*day),.37);
            c+=foamLight*(wake*(.46+.52*eddy)+riffle*(.04+.21*broken));
            if(p.y<.61) {
                float arch=(1.-smoothstep(.08,.108,abs(p.x-.195)));
                c*=1.-.28*arch*(1.-smoothstep(.004,.028,abs(p.y-.533)));
            }
            if(p.y<.563) {
                float above=1.-smoothstep(.49,.563,p.y);
                float upstream=1.-smoothstep(.483,.535,p.y);
                float ripple=n(vec2(p.x*.63-time*.012,p.y*9.));
                c=mix(c,foamLight*(.52+.31*ripple),.92*upstream);
                c=mix(c,pool+foamLight*(.08+.15*riffle),.52*above);
                c+=foamLight*upstream*.26*smoothstep(.61,.83,ripple);
            }
        }
        c*=.89+.11*smoothstep(.0,.023,p.y-edge);
    }
    c+=vec3(.035,.053,.069)*(.43+day)*slope;
    float foam=smoothstep(.107,.29,slope+.35*(a.b-.52));
    c+=vec3(.159,.173,.161)*foam*(.11+day*.71);
    c*=1.-.115*shade*day;
    float lens=(.26+foam*1.96)*(.41+.59*smoothstep(.006,.149,d));
    if(brook) lens*=smoothstep(.493,.56,p.y);
    float spread=.011+.113*f;
    float sx=p.x-sun.x+offset*.32;
    float mx=p.x-moon.x+offset*.32;
    float solar=sun.z==0. ? 0. : 1.-.93*smoothstep(.014,.108,heightMap(sun.xy-vec2(0.,.014)).r);
    c+=vec3(1.,.8,.487)*lens*sun.z*solar*(sun.z==0. ? 0. : spot(sx,spread)*.79+spot(sx,spread*3.)*.168);
    float visibleMoon=lunar==0. ? 0. : 1.-smoothstep(.014,.108,heightMap(moon.xy-vec2(0.,.014)).r);
    c+=vec3(.65,.83,1.)*lens*lunar*visibleMoon*.71*(lunar==0. ? 0. : spot(mx,spread)*.78+spot(mx,spread*2.4)*.134);
    float swirl=n(vec2(p.x*.83-drift*.002,p.y*6.7+.012*time));
    float steam=spot(d-.012+.033*(swirl-.5),.028)*swirl*(.14+.81*dawn+.75*fog+.26*rain);
    if(storm>.5) {
        float caps=smoothstep(.264,.52,slope+chop*.46)*smoothstep(.003,.068,d);
        c*=mix(vec3(.85,.89,.96),vec3(.63,.74,.83),day);
        c+=vec3(.33,.408,.472)*caps*(.27+.62*day)*(.54+.46*gustPower);
        float bounce=spot(p.x-strikeX+.38*offset,.04+.24*f);
        c+=vec3(.44,.63,1.)*flash*(.036+bounce*(.12+.38*foam+.49*caps));
        steam+=spot(d-.024+.058*(swirl-.53),.042)*(.09+.37*gustPower)*swirl;
    }
    return mix(c,mist,sat(steam+.21*fog));
}

// The art covers only the lower half. Keep the rigid rod and seat out
// of the wind mask. The reed bases stay fixed at the water's edge.
vec3 bank(vec2 p,vec3 back) {
    vec2 uv=vec2(p.x,p.y*2.-1.);
    float sides=1.-smoothstep(.07,.16,p.x)+smoothstep(.951,.986,p.x);
    float bend=sea ? 0. : sides*(1.-smoothstep(.5,p.x>.5 ? .755 : .855,p.y));
    float gust=sin(time*1.34+p.x*17.)+.39*sin(time*2.09+p.x*37.);
    if(blank.y>.5 && p.x>.875) bend*=1.-smoothstep(.64,.679,p.y);
    uv.x+=bend*(wind*.0027*gust+storm*(.005*gust-.014*gustPower));
    // Refract only submerged gravel, away from the exposed rocks.
    if(brook && p.y>.79 && p.x>.22 && p.x<.58){
        float strength=smoothstep(.79,.84,p.y)*smoothstep(.22,.29,p.x)*(1.-smoothstep(.53,.58,p.x));
        uv.y+=strength*.014*(n(vec2(p.x*.84-time*.038,p.y*7.))-.5);
    }
    // Refraction is limited to the strip of shallow water below the rig.
    if(p.y>.78 && p.x>.22 && p.x<.58) {
        float shoreY=.966-.168*smoothstep(.392,.75,p.x)-.1*(1.-smoothstep(.18,.36,p.x));
        float shallow=spot(p.y-shoreY+.047,.037)*smoothstep(.22,.275,p.x)*(1.-smoothstep(.53,.58,p.x));
        uv.y+=shallow*.024*(n(vec2(p.x*.8-drift*.003,p.y*6.+time*.042))-.5);
    }
    uv.y=min(539.5,uv.y*540.)/1020.;
    vec4 art=p.y>.5 ? texture2D(shore,uv) : vec4(0.);
    // Invert the grip rotation, then unbend only the flexible end. The rests,
    // ground and seat box are never sampled through the rod transform.
    if(blank.y>.5 && p.x>.55) {
        vec2 d=p*vec2(1920.,1080.)-swing.zw;
        vec2 q=blank.zw+vec2(dot(d,swing.xy),dot(d,vec2(-swing.y,swing.x)));
        float u=sat((1400.-q.x)/181.);
        q.y-=blank.x*u*u*(1.5-.5*u);
        if(q.x>=1200. && q.x<1920. && q.y>=600. && q.y<1080.) {
            vec2 texel=clamp(q-vec2(1200.,600.),vec2(.5),vec2(719.5,479.5));
            vec4 stick=texture2D(shore,(texel+vec2(128.,540.))/vec2(1920.,1020.));
            art=art*(1.-stick.a)+stick;
        }
    }
    if(art.a<.001) return back;
    vec3 base=art.rgb/max(art.a,.001);
    float value=dot(base,vec3(.26,.61,.13));
    float leaf=smoothstep(.045,.165,base.g-base.b)*smoothstep(-.042,.03,base.g-base.r);
    base=mix(base,vec3(1.24,1.15,.54)*value,leaf*.66*season.x);
    base=mix(base,vec3(1.57,.81,.36)*value,leaf*.91*season.y);
    base=mix(base,vec3(1.07,1.05,.94)*value,season.z*.51);
    if(season.w>.001 && p.y>.725) {
        float ground=smoothstep(.79,.91,p.y+.12*sides);
        // Keep snow off the upright face of the seat box.
        float wicker=smoothstep(.052,.14,base.r-base.g)*smoothstep(.78,.81,p.y);
        float box=blank.y>.5 ? smoothstep(.885,.90,p.x)*(1.-smoothstep(.90,.97,p.y)) : 0.;
        float dust=ground*(1.-wicker)*(1.-box)*smoothstep(.22,.57,value+.26*(n(p*5.)-.44));
        base=mix(base,vec3(.73,.81,.86)+value*.17,dust*season.w);
    }
    float direct=day*(1.-.29*cover-.14*shade-.28*storm);
    vec3 light=mix(vec3(.082,.145,.26)+lunar*vec3(.09,.135,.19),
                   mix(vec3(1.04,1.045,1.),vec3(1.28,.79,.48),warmth),direct);
    vec3 front=base*light+vec3(.008,.024,.051)*(.77+.23*cover);
    front+=vec3(.53,.70,.97)*flash*(.08+.68*value)*(.49+.51*spot(p.x-strikeX,.47));
    front=mix(front,mist,.18*fog+.027*rain);
    // Small surface glints above the submerged pebbles.
    float edge=4.*art.a*(1.-art.a)*smoothstep(.71,.85,p.y);
    float ripple=n(vec2(p.x*.91-drift*.003,p.y*11.+time*.035));
    front+=edge*smoothstep(.62,.83,ripple)*vec3(.32,.41,.42)*(.09+day);
    vec3 result=mix(back,front,art.a);
    if(sea && p.y>.72 && edge>.01) {
        // Shore alpha increases with the height of the submerged beach.
        // Trace the swash in that gradient and leave solid rocks untouched.
        float tide=.44+.26*sin(time*1.51+4.*p.x+3.*n(vec2(p.x*.78,time*.019)));
        float spray=n(vec2(p.x*3.6+time*.028,p.y*14.-time*.18));
        float lip=spot(art.a-tide+.34*(ripple-.5),.095);
        float froth=edge*(lip*.72+.31*spray)*smoothstep(.27,.63,spray);
        result=mix(result,vec3(.83,.94,.96)*(.16+.84*direct+.38*flash),froth);
    }
    return result;
}

// Both endpoints use the illustration's 1920 x 1080 coordinates.
vec3 tackle(vec2 p,vec3 c) {
    vec2 q=p*vec2(1920.,1080.);
    vec2 v=q-fishing.zw;
    float light=.31+.69*day-.18*day*storm+.36*flash;
    vec3 silver=vec3(.91,.978,1.)*light;
    float phase=fract(time*.41);
    float r=length(v*vec2(1.,6.25));
    float ring=spot(r-5.-17.*phase,1.9)*(1.-phase)+.58*spot(r-6.,1.65);
    c=mix(c,silver,.37*ring);
    float lean=tug.y, pull=tug.z;
    if(tug.w>=0.) {
        float wake=tug.w;
        float sr=length(vec2(v.x+lean*10.*wake,v.y*5.1));
        float crest=spot(sr-5.-44.*wake,2.8)+.63*spot(sr-3.-30.*wake,2.3);
        c=mix(c,vec3(.83,.955,1.)*(.52+.48*light),.82*crest*(1.-wake));
        c+=vec3(.19,.28,.32)*pull*spot(sr-7.,3.);
    }
    float height=max(0.,(sea ? 7. : 15.)-tug.x);
    // Keep the main line at the waterline, even when the antenna goes under.
    float t=(fishing.x-q.x)/max(1.,fishing.x-fishing.z);
    if(t>0. && t<1.) {
        float y=mix(fishing.y,fishing.w,t)+t*(1.-t)*30.*(1.-pull);
        c=mix(c,silver,(.42+.30*pull)*spot(q.y-y,.92));
    }
    if(abs(v.x)>20. || abs(v.y)>22.) return c;
    v.x+=v.y*lean;
    vec3 enamel=floatPaint.rgb*light;
    if(v.y>0.) {
        c=mix(c,enamel,.33*spot(v.x+1.16*sin(v.y*1.5+time),2.2)*spot(v.y,5.)*sat(height/10.));
    } else {
        v.y-=tug.x;
        if(abs(v.x)<9.9 && v.y> -16.9 && v.y<2.9) {
            vec2 cell=vec2(mod(floatPaint.w,4.),floor(floatPaint.w*.25));
            vec2 local=(v+vec2(10.,17.))*.05;
            vec4 dye=texture2D(shore,(vec2(0.,540.)+32.*(cell+local))/vec2(1920.,1020.));
            c=c*(1.-dye.a)+dye.rgb*light;
        }
    }
    return c;
}

void main() {
    vec2 p=vec2(gl_FragCoord.x/screen.x,1.-gl_FragCoord.y/screen.y);
    warmth=air.y*(1.-.93*cover);
    lunar=moon.z*moon.w*(1.-day);
    flash=squall.y;
    // Only the bank (including a lifted rod) and water need cloud shadows
    // when compositing the already shaded distant scene.
    bool drawBank=p.y>.5 || (blank.y>.5 && swing.y>0. && p.x>.55);
    shade=(screen.z<.5 || drawBank) ? skyCover(p)*(.28+.72*cover) : 0.;
    amber=mix(vec3(1.,.908,.669),vec3(1.,.556,.194),warmth);
    mist=mix(vec3(.154,.268,.452)+vec3(.062,.082,.098)*lunar,vec3(.981,.937,.802),day);
    mist=mix(mist,vec3(1.,.706,.408),warmth);
    mist=mix(mist,mix(vec3(.122,.186,.29),vec3(.767,.844,.873),day),cover*.98);
    if(storm>.5) {
        mist*=mix(vec3(.82,.87,.94),vec3(.55,.64,.76),day);
        mist+=flash*vec3(.11,.15,.22)*spot(p.x-strikeX,.33);
    }
    vec3 c;
    if(screen.z<.5) c=distantView(originalLake ? p : vec2(p.x,p.y*line/horizon));
    else {
        // The last atlas row records the shoreline offset in 1152p pixels.
        float edge=horizon;
        if(!originalLake && p.y>(brook ? .46 : .52)) {
            vec4 row=texture2D(grove,vec2(p.x,1.));
            edge=(611.+255.*(row.r-(brook ? row.b : 0.)))/1152.;
            if(brook && p.x<.222 && p.y<.50) {
                vec2 span=(500.+255.*texture2D(grove,vec2(p.x,1.-1.5/1152.)).rg)/1152.;
                if(p.y<span.y) edge=min(edge,span.x);
            }
        }
        if(p.y<=edge) c=mirrored(originalLake ? vec2(p.x,p.y*line/horizon) : p);
        else {
            // Below the wind mask and outside the refraction strip the
            // bank UV is static. Only fully opaque texels hide the water.
            bool covered=false;
            if(p.y>.855 && (p.x<=.22 || p.x>=.58)) {
                vec2 uv=vec2(p.x,min(539.5,(p.y*2.-1.)*540.)/1020.);
                covered=texture2D(shore,uv).a==1.;
            }
            c=covered ? vec3(0.) : water(p,edge);
        }
        if(wideRiver && p.x>.455 && p.y>.39 && p.y<.52) {
            vec2 pixel=p*vec2(2048.,1152.);
            c=car(car(c,pixel,traffic.x,1.),pixel,traffic.y,-1.);
        }
        vec4 motion=vec4(0.);
        if(clock.z>.5 && all(greaterThanEqual(p,overlayRect.xy)) && all(lessThan(p,overlayRect.zw))) {
            // Keep bilinear filtering inside the current upload at both edges.
            vec2 halfPixel=.5/vec2(1280.,720.);
            vec2 uv=clamp(p,overlayRect.xy+halfPixel,overlayRect.zw-halfPixel);
            motion=texture2D(visitors,uv);
        }
        // The rightmost reeds and angler's line are in front of the ship.
        // Pier caps, the gravel bar and channel buoys are behind it.
        bool foreground=wideRiver && p.y>.56 && p.y<.69 &&
                        (p.x>.969 || (p.x>.50 && p.x<.66));
        if(foreground) c=c*(1.-motion.a)+motion.rgb;
        if(p.y>edge && fishing.x>0. && p.x>.50 && p.x<.66 && p.y>.58 && p.y<.745) c=tackle(p,c);
        if(drawBank) c=bank(p,c);
        if(!foreground) c=c*(1.-motion.a)+motion.rgb;
        c*=1.-.094*dot(p-.5,p-.5);
        c+=(hash(gl_FragCoord.xy)-.5)*.009;
    }
    gl_FragColor=vec4(c,1.);
}
