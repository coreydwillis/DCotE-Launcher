#define COBJMACROS
#include <windows.h>
#include <d3d9.h>
#include <math.h>
#include <stdio.h>
#include "corona_render.h"

static void check(HRESULT hr, const char *step)
{
    if (FAILED(hr)) {
        fprintf(stderr, "%s -> %08lx\n", step, (DWORD)hr);
        ExitProcess(1);
    }
}

static DWORD pixel(IDirect3DDevice9 *dev, UINT x)
{
    IDirect3DSurface9 *source, *copy;
    D3DLOCKED_RECT lock;
    DWORD color;
    check(IDirect3DDevice9_GetRenderTarget(dev, 0, &source), "get render target");
    check(IDirect3DDevice9_CreateOffscreenPlainSurface(dev, 128, 128, D3DFMT_X8R8G8B8,
          D3DPOOL_SYSTEMMEM, &copy, NULL), "create readback surface");
    check(IDirect3DDevice9_GetRenderTargetData(dev, source, copy), "read back");
    check(IDirect3DSurface9_LockRect(copy, &lock, NULL, D3DLOCK_READONLY), "lock readback");
    color = *(DWORD *)((BYTE *)lock.pBits + 64 * lock.Pitch + x * sizeof(DWORD)) & 0xFFFFFF;
    IDirect3DSurface9_UnlockRect(copy);
    IDirect3DSurface9_Release(copy);
    IDirect3DSurface9_Release(source);
    return color;
}

int main(void)
{
    D3DPRESENT_PARAMETERS pp = { 0 };
    D3DVIEWPORT9 vp;
    CoronaSprite sprite;
    const float matrix[16] = { 1,0,0,0, 0,1,0,0, 0,0,1.001f,1, 0,0,-10.01f,0 };
    const float p[3] = { 0,0,160 };
    float depths[3];
    const char *scenes[] = { "unobstructed", "fixture surface", "foreground wall" };
    IDirect3D9 *d3d = Direct3DCreate9(D3D_SDK_VERSION);
    IDirect3DDevice9 *dev = NULL;
    IDirect3DTexture9 *texture = NULL;
    IDirect3DVertexBuffer9 *stream = NULL, *returned_stream = NULL;
    UINT offset, stride, i;
    HWND wnd = CreateWindowExA(0, "STATIC", "Corona smoke test", WS_POPUP,
                               0, 0, 128, 128, NULL, NULL, GetModuleHandleA(NULL), NULL);
    const DWORD expected = 0x101010;
    if (!wnd || !d3d)
        return 1;
    pp.BackBufferWidth = pp.BackBufferHeight = 128;
    pp.BackBufferFormat = D3DFMT_X8R8G8B8;
    pp.Windowed = TRUE;
    pp.SwapEffect = D3DSWAPEFFECT_DISCARD;
    pp.hDeviceWindow = wnd;
    pp.EnableAutoDepthStencil = TRUE;
    pp.AutoDepthStencilFormat = D3DFMT_D24S8;
    check(IDirect3D9_CreateDevice(d3d, 0, D3DDEVTYPE_HAL, wnd,
          D3DCREATE_HARDWARE_VERTEXPROCESSING | D3DCREATE_PUREDEVICE, &pp, &dev), "create pure hardware D3D9 device");
    check(IDirect3DDevice9_GetViewport(dev, &vp), "read viewport");
    check(corona_texture(dev, &texture), "build generated halo texture");
    if (corona_vertices(&vp, matrix, p, 6, 6000, 24, 0, CORONA_WARM, &sprite) ||
        corona_vertices(&vp, matrix, p, 6, 100, 24, 128, CORONA_WARM, &sprite) ||
        !corona_vertices(&vp, matrix, p, 6, 6000, 24, 128, CORONA_WARM, &sprite) ||
        !sprite.has_core || !(sprite.core[0].z < sprite.halo[0].z))
        return 2;
    depths[0] = 1.0f;
    depths[1] = (sprite.halo[0].z + sprite.core[0].z) * 0.5f;
    depths[2] = 0.5f;
    check(IDirect3DDevice9_CreateVertexBuffer(dev, 128, 0, 0, D3DPOOL_MANAGED, &stream, NULL), "create sentinel stream");
    check(IDirect3DDevice9_SetStreamSource(dev, 0, stream, 0, 24), "set sentinel stream");
    for (i = 0; i < 3; i++) {
        DWORD actual, rim;
        check(IDirect3DDevice9_Clear(dev, 0, NULL, D3DCLEAR_TARGET | D3DCLEAR_ZBUFFER,
              D3DCOLOR_XRGB(16,16,16), depths[i], 0), "clear target and depth");
        check(IDirect3DDevice9_BeginScene(dev), "begin scene");
        check(corona_draw(dev, texture, &sprite), "draw halo and restore state");
        check(IDirect3DDevice9_EndScene(dev), "end scene");
        check(IDirect3DDevice9_GetStreamSource(dev, 0, &returned_stream, &offset, &stride), "check restored stream");
        if (returned_stream != stream || offset || stride != 24)
            return 3;
        IDirect3DVertexBuffer9_Release(returned_stream);
        actual = pixel(dev, 64);
        rim = pixel(dev, 77);
        printf("%s: center=%06lx rim=%06lx\n", scenes[i], actual, rim);
        if ((i < 2 && actual <= expected) || (i == 0 && (rim <= expected || rim >= actual)) ||
            (i >= 1 && rim != expected) || (i == 2 && actual != expected))
            return 4;
    }
    /* a wall lamp (size 2.5) over its lit glass must not turn white; the gate lantern (size 6) stays brighter */
    {
        static const float sizes[] = { 6, 2.5f };
        DWORD center[2];
        for (i = 0; i < 2; i++) {
            if (!corona_vertices(&vp, matrix, p, sizes[i], 6000, 24, 252, CORONA_WARM, &sprite))
                return 5;
            check(IDirect3DDevice9_Clear(dev, 0, NULL, D3DCLEAR_TARGET | D3DCLEAR_ZBUFFER,
                  D3DCOLOR_XRGB(64,64,64), 1.0f, 0), "clear target and depth");
            check(IDirect3DDevice9_BeginScene(dev), "begin scene");
            check(corona_draw(dev, texture, &sprite), "draw lamp");
            check(IDirect3DDevice9_EndScene(dev), "end scene");
            center[i] = pixel(dev, 64) & 0xFF;
            printf("size %.1f: center blue=%lu radius=%.1f\n", sizes[i], center[i], (sprite.halo[1].x - sprite.halo[0].x) / 2);
        }
        if (center[1] >= center[0] || center[1] > 215 || center[1] < 100)
            return 6;
    }
    /* blue and red lamps */
    for (i = CORONA_WARM; i <= CORONA_RED; i++) {
        DWORD c;
        if (!corona_vertices(&vp, matrix, p, 6, 6000, 24, 128, i, &sprite))
            return 7;
        check(IDirect3DDevice9_Clear(dev, 0, NULL, D3DCLEAR_TARGET | D3DCLEAR_ZBUFFER, 0, 1.0f, 0), "clear target and depth");
        check(IDirect3DDevice9_BeginScene(dev), "begin scene");
        check(corona_draw(dev, texture, &sprite), "draw colored lamp");
        check(IDirect3DDevice9_EndScene(dev), "end scene");
        c = pixel(dev, 77);
        printf("tint %u: rim=%06lx\n", i, c);
        if (i == CORONA_BLUE ? (c & 0xFF) <= c >> 16 : c >> 16 <= (c & 0xFF))
            return 8;
    }
    IDirect3DVertexBuffer9_Release(stream);
    IDirect3DTexture9_Release(texture);
    IDirect3DDevice9_Release(dev);
    IDirect3D9_Release(d3d);
    DestroyWindow(wnd);
    puts("PASS: bright source, soft halo, foreground occlusion, authored intensity and range, restored stream.");
    return 0;
}
