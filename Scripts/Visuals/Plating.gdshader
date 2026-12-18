shader_type canvas_item;
render_mode unshaded;

uniform float battle_time;
varying flat vec4 paint;

void vertex() {
    paint = floor(COLOR * 255.0 + 0.5);
}

float grain(vec2 p) {
    vec3 n = fract(p.xyx * vec3(0.1031,0.1030,0.0973));
    n += dot(n,n.yzx + 33.33);
    return fract((n.x+n.y)*n.z);
}

// Negative distance cuts the outer plate away. The scar runs inward
// from the entry edge, getting wider and hotter as hits accumulate.
vec2 cut(vec2 p, vec2 half_size, float mark, bool building, float rough) {
    float loss = floor(mark/16.0)/15.0;
    float angle = mod(mark,16.0)*0.39269908;
    vec2 side = vec2(cos(angle),sin(angle));
    vec2 d = p/half_size;
    if (!building) d *= max(abs(side.x),abs(side.y));
    float along = dot(d,side);
    float across = dot(d,vec2(-side.y,side.x));
    float width = building ? 0.07 + loss*0.88 : 0.12 + loss*0.74;
    float dist = length(vec2((along-(building ? 0.76 : 0.95))*0.86,across*1.14)) - width;
    float split = abs(across + 0.16*sin(along*6.0)) + max(0.0,0.77-loss*1.4-along) - 0.04;
    return vec2(min(dist,building ? split : max(split,0.64-loss*0.32-along))+rough,loss);
}

void fragment() {
    // Only plate draws carry the marker byte. Text, glows and bars use regular tint.
    if (paint.a==254.0 && paint.b>0.0 && paint.b<96.0 && paint.r>=16.0) {
        bool building = paint.b>=16.0;
        vec4 plate = texture(TEXTURE,UV);
        vec2 texel = floor(UV/TEXTURE_PIXEL_SIZE)+0.5;
        vec2 half_size = building ? vec2(paint.b) : 8.0*vec2(mod(paint.b,4.0),floor(paint.b/4.0));
        vec2 p = building ? mod(texel,176.0)-88.0 : mod(texel,48.0)-half_size;
        float noise = grain(p);
        float rough = (noise-0.5)*0.09 + (grain(floor(p/(building?5.0:2.0)))-0.5)*0.24;
        if (building) rough += (grain(floor(p/vec2(13.0,9.0)))-0.5)*0.38;
        vec2 wound = cut(p,half_size,paint.r,building,rough);
        if (paint.g>=16.0) {
            vec2 second = cut(p,half_size,paint.g,building,rough);
            if (second.x<wound.x) wound = second;
        }
        float dist = wound.x;
        float loss = wound.y;
        float heat = smoothstep(0.20,0.78,loss);
        vec3 col = plate.rgb * mix(0.40+noise*0.2,1.0,smoothstep(-0.02,0.22,dist));
        if (dist<0.0) {
            // Riveted lattice and conduit layer under the torn skin.
            float span = building ? 14.0 : 8.0;
            vec2 grid = mod(floor(p),span);
            float panel = grain(floor(p/span));
            float crossbar = mod(grid.x+(panel>0.5 ? grid.y : -grid.y),span);
            bool rib = grid.x<2.0 || grid.y<2.0 || crossbar<2.0;
            vec3 steel = vec3(0.25,0.36,0.47);
            vec3 frame = rib ? steel*(0.55+noise*0.65+panel*0.25) : vec3(0.034,0.056,0.091);
            if (grid.x==0.0 && grid.y==0.0) frame=vec3(0.7,0.77,0.8);
            if (grid.x==3.0 && grid.y>2.0 && panel<0.7) frame=vec3(0.62,0.24,0.09);
            if (building && panel>0.63 && min(grid.x,grid.y)>3.0) {
                frame = mix(steel,plate.rgb,0.55)*(0.47+noise*0.23);
                if (grid.y==4.0) frame += vec3(0.34);
                if (mod(grid.y,3.0)==1.0 && grid.y>5.0 && grid.x<12.0) frame*=0.25;
            }
            if (building && panel<0.22 && crossbar<3.0 && grid.x>5.0)
                frame = vec3(0.97,0.31,0.05)*(0.6+0.4*sin(battle_time*5.0+panel*60.0));
            col = mix(col*0.6,frame,smoothstep(0.11,0.48,loss));
            if (building && loss>0.72 && panel<0.63 && dist < -0.37 && grid.x>3.0 && (!rib || panel<0.16)) plate.a=0.0;
        }
        float edge = building ? 0.036 : 0.10;
        if (abs(dist)<edge) {
            float flicker = 0.55+0.15*sin(battle_time*2.0+floor(p.y/3.0)+p.x*0.3);
            vec3 hot = mix(vec3(0.85,0.12,0.015),vec3(1.0,0.87,0.38),noise*0.7+flicker*0.3);
            col = mix(vec3(0.16,0.10,0.09),hot,heat*(0.75+0.25*flicker));
        } else if (dist>edge && dist<edge*1.8) {
            col += vec3(0.57,0.14,0.025)*heat;
        }
        COLOR = vec4(col,plate.a);
    }
}
