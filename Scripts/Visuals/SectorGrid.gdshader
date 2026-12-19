shader_type canvas_item;
render_mode unshaded;

varying vec2 world;

void vertex() {
    world = VERTEX;
}

// Fraction of a screen pixel covered by a world-space line. The weights on
// adjacent pixels add up to the same width as the camera moves between them.
float coverage(vec2 units_per_pixel, float pitch, float width) {
    vec2 d = abs(mod(world + pitch * 0.5, pitch) - pitch * 0.5) / units_per_pixel;
    vec2 half_width = 0.5 * max(vec2(1.0), vec2(width) / units_per_pixel);
    vec2 ink = clamp(half_width + 0.5 - d, vec2(0.0), vec2(1.0));
    return max(ink.x, ink.y);
}

void fragment() {
    vec2 units = max(fwidth(world), vec2(0.0001));
    float spacing = 100.0 / units.x;
    float major = coverage(units, 500.0, 1.4) * mix(0.58, 1.0, smoothstep(8.0, 80.0, spacing));
    float minor = coverage(units, 100.0, 1.0) * 0.48 * smoothstep(14.0, 46.0, spacing);
    COLOR.a *= max(major, minor);
}
