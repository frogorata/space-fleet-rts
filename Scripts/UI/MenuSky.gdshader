shader_type canvas_item;
render_mode unshaded;

// Sample on a fixed pixel grid. Only the atmosphere moves across the terrain.
uniform vec2 viewport_size = vec2(1440.0,900.0);
uniform sampler2D noise_map : repeat_enable, filter_linear;
uniform float age;
uniform float season;

float grain(vec2 p) {
    return texture(noise_map,p/256.0).r;
}
float ridges(vec2 uv) {
    float a=grain(uv);
    float b=grain(uv*2.15+11.0);
    float c=grain(uv*4.85+47.0);
    float d=grain(uv*10.1+21.0);
    return a*.45+b*.29+c*.17+d*.09;
}
float hash(vec2 p) {
    vec3 n=fract(p.xyx*vec3(.1031,.1030,.0973));
    n+=dot(n,n.yzx+33.33);
    return fract((n.x+n.y)*n.z);
}
vec3 sky(vec2 p, vec2 px) {
    vec2 cell=floor(px/13.0);
    float s=hash(cell);
    vec2 d=abs(mod(px,13.0)-floor(vec2(hash(cell+7.0),hash(cell+1.0))*11.0)-1.0);
    vec3 col=vec3(.009,.019,.042);
    if(s>.76) {
        float t=0.76+0.24*sin(1.7*age+s*470.);
        float core=step(d.x+d.y,.1)+step(.984,s)*step(d.x+d.y,1.1)*.52;
        col+=mix(vec3(.33,.56,.84),vec3(1.,.88,.64),hash(cell-2.0))*
            (core*t*(s-.67)*3.2+step(.98,s)*.21*exp(-length(d)*.8));
    }
    return col;
}
void fragment() {
    float pitch=max(2.0,round(viewport_size.y/408.0));
    vec2 px=floor(UV*viewport_size/pitch);
    vec2 p=(px+.5)*pitch/viewport_size.y;
    float aspect=viewport_size.x/viewport_size.y;
    vec2 center=vec2(aspect*.91,1.65);
    vec2 pos=p-center;
    float r=1.38;
    float h=r-length(pos);
    float az=atan(pos.x,-pos.y);
    float sun_angle=-.218;
    vec2 sun=center+vec2(sin(sun_angle),-cos(sun_angle))*r;
    vec2 ds=p-sun;
    float light=exp(-abs(az-sun_angle)*2.7);
    float cool=step(1.5,season);
    vec3 dawn=mix(vec3(1.,.45,.16),vec3(1.,.36,.27),step(.5,season));
    dawn=mix(dawn,vec3(.91,.48,.29),cool);
    vec3 night=vec3(.055,.105,.205);
    vec3 col;
    if (h<0.) {
        col=sky(p,px);
        vec2 neb=vec2(p.x*3.,p.y*7.+p.x*3.)+season*23.;
        float dust=max(0.,ridges(neb+grain(neb*1.6)*1.5)-.38);
        col+=dust*dust*mix(vec3(.13,.25,.58),vec3(.52,.19,.16),light);
        col+=vec3(.075,.17,.42)*exp(h*15.);
        col+=mix(vec3(.1,.45,.93),dawn,smoothstep(.03,.46,light))*exp(h*63.)*(.46+light);
        col+=dawn*(.76*exp(-length(ds)*7.)+.87*exp(-length(ds)*24.));
        col+=vec3(1.,.86,.52)*(.35*exp(-abs(ds.y)*260.-abs(ds.x)*7.)+step(length(ds),.028));
    } else {
        // Increasing radial spacing towards the viewer foreshortens the distant dunes.
        vec2 land=vec2(az*12.,sqrt(h+.001)*19.)+season*26.;
        vec2 warp=vec2(grain(land*.65),grain(land*.65+41.0));
        vec2 q=land+warp*2.35;
        float basin=ridges(q);
        float strata=ridges(q*vec2(2.5,6.0)+basin*5.);
        float dune=basin*.67+strata*.33;
        float shade=floor(clamp((dune-.25)*2.55,0.,1.)*7.)/7.;
        float day=exp(-h*(2.45+5.0*(1.-light)))*(.23+.91*light);
        vec3 dark=mix(vec3(.033,.065,.132),vec3(.165,.228,.35),shade);
        vec3 sand=mix(vec3(.46,.19,.15),vec3(1.,.65,.32),shade);
        sand=mix(sand,mix(vec3(.38,.115,.15),vec3(.95,.49,.28),shade),step(.5,season));
        sand=mix(sand,mix(vec3(.215,.15,.29),vec3(.94,.58,.42),shade),cool);
        col=mix(dark,sand,clamp(day*(.72+shade*.62),0.,1.));
        vec2 clouds=vec2(az*11.,sqrt(h+.004)*16.);
        vec2 vortex=clouds-vec2(-3.1+season*.73,9.3);
        float dist=length(vortex);
        float turn=exp(-dist*dist*.35)*(4.5+.55*sin(age*.31));
        clouds+=mat2(vec2(cos(turn),sin(turn)),vec2(-sin(turn),cos(turn)))*vortex-vortex;
        clouds.x+=age*.08;
        float wind=ridges(clouds*vec2(1.3,3.8)+grain(clouds+age*.022)*2.+season*16.);
        float cloud=floor(smoothstep(.57,.84,wind+.08*exp(-dist))*5.)*.2;
        col=mix(col,mix(vec3(.36,.43,.58),vec3(1.,.85,.56),day),cloud*(.32+.54*day));
        col+=dawn*(exp(-h*31.)*light*.68+exp(-length(ds)*14.)*.53);
        col+=mix(vec3(.23,.51,.89),vec3(1.,.91,.56),light)*exp(-h*245.);
        col*=1.-.44*smoothstep(.46,.85,h);
    }
    col*=.35+.65*smoothstep(.06,.48,UV.x);
    COLOR=vec4(col,1.);
}
