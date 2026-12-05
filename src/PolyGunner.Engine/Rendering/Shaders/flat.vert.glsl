#version 330 core
// Flat-shaded mesh vertex shader with optional Super FX-style vertex snapping.

layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec4 aColour;   // rgb + "lit" factor in alpha

uniform mat4 uModel;
uniform mat4 uModelViewProjection;
uniform bool uSnap;
uniform vec2 uSnapResolution;            // low-res target size in pixels
uniform vec3 uCameraPosition;            // world space, for the distance fade

flat out vec3 vNormal;
flat out vec4 vColour;
out float vDistance;
out vec3 vWorld;

void main()
{
    vec4 clip = uModelViewProjection * vec4(aPosition, 1.0);

    // Snap to the low-res pixel grid. Done in NDC then restored to clip space so that
    // perspective division and clipping still behave.
    if (uSnap && clip.w > 0.0)
    {
        vec2 halfRes = uSnapResolution * 0.5;
        vec2 ndc = clip.xy / clip.w;
        ndc = floor(ndc * halfRes + 0.5) / halfRes;
        clip.xy = ndc * clip.w;
    }

    gl_Position = clip;
    vNormal = mat3(uModel) * aNormal;
    vColour = aColour;
    vWorld = (uModel * vec4(aPosition, 1.0)).xyz;
    vDistance = length(vWorld - uCameraPosition);
}
