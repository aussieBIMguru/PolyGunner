#version 330 core
// HUD quads in virtual canvas pixels (origin top-left) mapped to the letterboxed viewport.

layout(location = 0) in vec2 aPosition;
layout(location = 1) in vec4 aColour;

uniform vec2 uCanvas;

out vec4 vColour;

void main()
{
    vec2 ndc = vec2(aPosition.x / uCanvas.x * 2.0 - 1.0, 1.0 - aPosition.y / uCanvas.y * 2.0);
    gl_Position = vec4(ndc, 0.0, 1.0);
    vColour = aColour;
}
