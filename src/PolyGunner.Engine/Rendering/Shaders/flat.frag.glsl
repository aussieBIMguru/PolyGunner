#version 330 core
// One directional light + ambient, with optional quantisation into hard brightness bands.

flat in vec3 vNormal;
flat in vec4 vColour;

uniform vec3 uLightDirection;   // direction the light travels (normalised)
uniform float uAmbient;         // 0..1
uniform float uLightLevels;     // 0 = smooth, otherwise number of bands

out vec4 FragColour;

void main()
{
    float diffuse = max(dot(normalize(vNormal), -uLightDirection), 0.0);
    float light = uAmbient + (1.0 - uAmbient) * diffuse;

    if (uLightLevels > 0.5)
    {
        light = floor(light * uLightLevels + 0.5) / uLightLevels;
        light = max(light, uAmbient);
    }

    // Alpha is the lit factor: 0 = full-bright glow, 1 = fully shaded.
    light = mix(1.0, light, vColour.a);

    FragColour = vec4(vColour.rgb * light, 1.0);
}
