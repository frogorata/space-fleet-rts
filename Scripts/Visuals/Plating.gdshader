shader_type canvas_item;
render_mode unshaded;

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

float break_distance(vec2 wound) {
    return wound.y>0.52 ? wound.x + 0.39 - 0.45*(wound.y-0.52) : 1.0;
}

void fragment() {
    // Only plate draws carry the marker byte. Text, glows and bars use regular tint.
    bool module_sheet = abs(TEXTURE_PIXEL_SIZE.x*512.0-1.0)<0.001;
    bool atlas = module_sheet || abs(TEXTURE_PIXEL_SIZE.x*1056.0-1.0)<0.001;
    float footprint = length(fwidth(UV)/TEXTURE_PIXEL_SIZE);
    // On scorched tiles blue contains the local direction and dimensions.
    bool scorched = module_sheet && (paint.a==250.0 || paint.a==251.0);
    bool remnant = module_sheet && (paint.a==252.0 || paint.a==253.0);
    bool wreck = paint.a==249.0 || (scorched && paint.a==251.0) || (remnant && paint.a==253.0);
    if (remnant || scorched || (atlas && paint.b>=133.0 && paint.b<=216.0 &&
            (wreck || (paint.a>=128.0 && paint.a<=248.0 && paint.r>=16.0)))) {
        float geometry = (remnant || scorched) ? mod(paint.b,16.0) : paint.b-128.0;
        bool building = geometry>=16.0;
        vec4 plate = texture(TEXTURE,UV);
        if (plate.a==0.0) discard;
        vec2 texel = floor(UV/TEXTURE_PIXEL_SIZE)+0.5;
        vec2 half_size = building ? vec2(geometry) : 8.0*vec2(mod(geometry,4.0),floor(geometry/4.0));
        vec2 p = building ? mod(texel,176.0)-88.0 : mod(texel,48.0)-half_size;
        float noise = grain(p);
        float rough = (noise-0.5)*0.09 + (grain(floor(p/(building?5.0:2.0)))-0.5)*0.24;
        if (building) rough += (grain(floor(p/vec2(13.0,9.0)))-0.5)*0.38;
        vec2 wound = paint.r>=16.0 ? cut(p,half_size,paint.r,building,rough) : vec2(10.0,0.0);
        float broken = break_distance(wound);
        float temperature = mod(paint.a-128.0,11.0)*0.1;
        if (paint.g>=16.0) {
            vec2 second = cut(p,half_size,paint.g,building,rough);
            // A shallower overlapping hit may own the colour here, but it
            // cannot replace a section already lost to the deeper breach.
            if (building || remnant) broken = min(broken,break_distance(second));
            if (second.x<wound.x) {
                wound = second;
                temperature = floor((paint.a-128.0)/11.0)*0.1;
            }
        }
        float dist = wound.x;
        float loss = wound.y;
        float heat = (wreck || scorched || remnant) ? 0.0 : smoothstep(0.08,0.65,loss)*temperature;
        vec3 col = plate.rgb * mix(0.40+noise*0.2,1.0,smoothstep(-0.02,0.22,dist));
        if (dist<0.0 || remnant) {
            // Riveted lattice and conduit layer under the torn skin.
            float span = building ? 14.0 : 8.0;
            vec2 grid = mod(floor(p),span);
            float panel = grain(floor(p/span));
            float crossbar = mod(grid.x+(panel>0.5 ? grid.y : -grid.y),span);
            bool rib = grid.x<2.0 || grid.y<2.0 || crossbar<2.0;
            vec3 steel = vec3(0.25,0.36,0.47);
            // Keep the breach readable when a ship cell spans just a few screen pixels.
            float distant = building ? 0.0 : smoothstep(1.25,3.8,footprint);
            vec3 frame = rib ? steel*(0.55+noise*0.65+panel*0.25) : vec3(0.034,0.056,0.091);
            if (grid.x==0.0 && grid.y==0.0) frame=vec3(0.7,0.77,0.8);
            if (grid.x==3.0 && grid.y>2.0 && panel<0.7) frame=vec3(0.62,0.24,0.09);
            if (building && panel>0.63 && min(grid.x,grid.y)>3.0) {
                frame = mix(steel,plate.rgb,0.55)*(0.47+noise*0.23);
                if (grid.y==4.0) frame += vec3(0.34);
                if (mod(grid.y,3.0)==1.0 && grid.y>5.0 && grid.x<12.0) frame*=0.25;
            }
            if (building && panel<0.22 && crossbar<3.0 && grid.x>5.0)
                frame = mix(vec3(0.25,0.13,0.08),vec3(1.0,0.39,0.04),heat);
            col = mix(col*0.6,frame,smoothstep(0.11,0.48,loss));
            float edge = -1.0;
            if (remnant) {
                // Leave torn spars opposite the final strike, within the original silhouette.
                float angle = floor(paint.b/16.0)*0.39269908;
                edge = dot(p/half_size,vec2(cos(angle),sin(angle)));
                float tear = edge + rough + 0.32*(grain(floor(p/3.0))-0.5);
                vec2 rim = half_size-abs(p);
                bool girder = rib || min(rim.x,rim.y)<1.9;
                if (tear>0.23 || (!girder && tear>-0.56)) discard;
                col = girder ? frame*0.8 : plate.rgb*vec3(0.32,0.25,0.22);
                if (min(rim.x,rim.y)<1.9) col=steel*(0.6+noise*0.7);
                if (tear>0.01 && noise>0.59) col=vec3(0.86,0.31,0.09);
            }
            if (distant>0.0 && !wreck) {
                vec3 beam = mix(vec3(0.07,0.13,0.22),vec3(0.29,0.53,0.67),step(0.5,grid.x)*step(grid.x,2.0));
                if (remnant) {
                    if (edge>-0.13) beam=vec3(0.92,0.38,0.10);
                } else if (dist>-0.13) beam=mix(vec3(0.68,0.28,0.08),vec3(1.0,0.62,0.16),heat);
                col=mix(col,beam,distant*0.8);
            }
            // Fracture the exposed lattice in fixed, contiguous chunks. Missing sections
            // widen with damage, never with time. Keep a few long girders across each hole.
            if ((building || remnant) ? broken<1.0 : loss>0.52) {
                float chunk = grain(floor((p+3.0)/(building ? 7.0 : 3.0)));
                float fracture = ((building || remnant) ? broken : break_distance(wound)) + (chunk-0.5)*0.29;
                fracture += rib ? 0.12 + 0.24*panel : 0.0;
                if (fracture<0.0) plate.a=0.0;
                else if (fracture<(building ? 0.046 : 0.095)) {
                    col = mix(rib ? vec3(0.51,0.54,0.57) : vec3(0.10,0.08,0.08),
                        vec3(1.0,0.22+noise*0.51,0.045),heat);
                }
            }
        }
        float edge = building ? 0.036 : 0.10;
        if (abs(dist)<edge) {
            vec3 hot = mix(vec3(0.82,0.09,0.01),vec3(1.0,0.89,0.42),heat*noise);
            col = mix(vec3(0.21,0.14,0.12)*(0.8+noise*0.5),hot,heat);
        } else if (dist>edge && dist<edge*1.8) {
            col += vec3(0.57,0.14,0.025)*heat;
        }
        if (scorched) {
            float angle = floor(paint.b/16.0)*0.39269908;
            vec2 side = vec2(cos(angle),sin(angle));
            float distance_to_blast = length(p/half_size - side*0.94) + rough + noise*0.18;
            float soot = 1.0-smoothstep(0.25,1.63,distance_to_blast);
            col *= mix(vec3(1.0),vec3(0.31,0.18,0.12),soot);
            col += vec3(0.26,0.075,0.012)*soot*step(0.86,noise);
        }
        // Keep the original cuts and broken ribs. Obsolete panels can fall away,
        // but the wreck pass must never make a transparent fragment opaque.
        if (wreck) {
            if (plate.a==0.0) discard;
            float seam = abs(dist + 0.04) + (noise-0.5)*0.07;
            if (seam<0.042 && noise<0.82) discard;
            float brightness = dot(col,vec3(0.30,0.50,0.20));
            col = vec3(0.58,0.72,0.90)*brightness*(0.78+0.22*noise);
            if (seam<0.09 && noise>0.72) col=vec3(0.58,0.30,0.14);
        }
        COLOR = vec4(col,plate.a);
    }
}
