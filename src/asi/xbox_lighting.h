/* Xbox lighting adapted from CoCFix (Peter Lockett, MIT).
 * Identify character shaders by their file open, then check the bytecode.
 * GOG reuses the same bytecode for different character materials. */
#include "xbox_lighting_sources.h"

typedef HRESULT (STDMETHODCALLTYPE *CreateShaderVS)(IDirect3DDevice9 *, const DWORD *, IDirect3DVertexShader9 **);
typedef HRESULT (STDMETHODCALLTYPE *CreateShaderPS)(IDirect3DDevice9 *, const DWORD *, IDirect3DPixelShader9 **);
static CreateShaderVS lighting_create_vs;
static CreateShaderPS lighting_create_ps;

enum { LIGHTMAP, LIGHTMAP_DETAIL, SKIN, SKIN_DAMAGE, SKIN_SPEC, SKIN_SPEC_DAMAGE, MOVABLE };
static struct {
    wchar_t file[MAX_PATH];
    DWORD size;
    DWORD *bytes;
    int kind;
} lighting_shaders[32];
static UINT lighting_count;
static DWORD lighting_pixel_file = TLS_OUT_OF_INDEXES;

static int lighting_kind(const wchar_t *name)
{
    static const wchar_t *const pixels[] = {
        L"BackgroundDiffuseLmap.pso", L"BackgroundDiffuseLmapDetail.pso", L"SkinningBump_0.pso",
        L"SkinningBump_0_Damage.pso", L"SkinningBumpSpec_16.pso", L"SkinningBumpSpec_16_Damage.pso"
    };
    UINT i;
    size_t len = wcslen(name);
    for (i = 0; i < ARRAYSIZE(pixels); i++)
        if (!_wcsicmp(name, pixels[i]))
            return (int)i;
    if (len > 20 && !_wcsnicmp(name, L"Movable_VertexLight_", 20) && !_wcsicmp(name + len - 4, L".vso"))
        return MOVABLE;
    return -1;
}

/* The next pixel shader creation on this thread belongs to the last pixel
 * shader file opened. Unrecognized files (including SkinningBumpSpec_16_Glow)
 * and overrides clear the slot rather than inheriting an earlier material. */
static void lighting_note_file(const wchar_t *path, BOOL stock)
{
    const wchar_t *name, *folder;
    size_t len;
    UINT i;
    if (lighting_pixel_file == TLS_OUT_OF_INDEXES || !path)
        return;
    name = path + wcslen(path);
    while (name > path && name[-1] != L'\\' && name[-1] != L'/')
        name--;
    len = wcslen(name);
    if (len < 5 || _wcsicmp(name + len - 4, L".pso"))
        return;
    TlsSetValue(lighting_pixel_file, NULL);
    folder = name > path ? name - 1 : path;
    while (folder > path && folder[-1] != L'\\' && folder[-1] != L'/')
        folder--;
    if (!stock || name - folder != 8 || _wcsnicmp(folder, L"SHADERS", 7))
        return;
    for (i = 0; i < lighting_count; i++) {
        if (lighting_shaders[i].kind != MOVABLE && !_wcsicmp(lighting_shaders[i].file, name)) {
            TlsSetValue(lighting_pixel_file, (void *)(UINT_PTR)(i + 1));
            return;
        }
    }
}

static int lighting_take_pixel_file(void)
{
    UINT_PTR saved;
    if (lighting_pixel_file == TLS_OUT_OF_INDEXES)
        return -1;
    saved = (UINT_PTR)TlsGetValue(lighting_pixel_file);
    TlsSetValue(lighting_pixel_file, NULL);
    return saved ? (int)saved - 1 : -1;
}

static void lighting_load_originals(void)
{
    wchar_t folder[MAX_PATH], path[MAX_PATH], *slash;
    WIN32_FIND_DATAW file;
    HANDLE search;
    DWORD len = GetModuleFileNameW(NULL, folder, ARRAYSIZE(folder));
    if (!len || len >= ARRAYSIZE(folder))
        return;
    slash = wcsrchr(folder, L'\\');
    if (!slash) return;
    *slash = 0;
    slash = wcsrchr(folder, L'\\');
    if (!slash || (size_t)(slash - folder) + ARRAYSIZE(L"\\Resources\\PC\\SHADERS\\*") > ARRAYSIZE(folder))
        return;
    wcscpy(slash, L"\\Resources\\PC\\SHADERS\\");
    swprintf_s(path, ARRAYSIZE(path), L"%ls*", folder);
    search = FindFirstFileW(path, &file);
    if (search == INVALID_HANDLE_VALUE)
        return;
    do {
        int kind = lighting_kind(file.cFileName);
        DWORD size = file.nFileSizeLow, got;
        DWORD *bytes;
        HANDLE input;
        if (kind < 0 || (file.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) || file.nFileSizeHigh ||
            size < 8 || size > 32768 || size % sizeof(DWORD) ||
            wcslen(folder) + wcslen(file.cFileName) >= ARRAYSIZE(path))
            continue;
        swprintf_s(path, ARRAYSIZE(path), L"%ls%ls", folder, file.cFileName);
        input = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, 0, NULL);
        if (input == INVALID_HANDLE_VALUE)
            continue;
        bytes = (DWORD *)malloc(size);
        if (bytes && ReadFile(input, bytes, size, &got, NULL) && got == size &&
            bytes[size / sizeof(DWORD) - 1] == 0x0000FFFF) {
            wcscpy(lighting_shaders[lighting_count].file, file.cFileName);
            lighting_shaders[lighting_count].kind = kind;
            lighting_shaders[lighting_count].size = size;
            lighting_shaders[lighting_count++].bytes = bytes;
        } else {
            free(bytes);
        }
        CloseHandle(input);
    } while (lighting_count < ARRAYSIZE(lighting_shaders) && FindNextFileW(search, &file));
    FindClose(search);
    logm("Xbox lighting: %u reference shaders loaded", lighting_count);
}

static BOOL lighting_bytes_match(UINT slot, const DWORD *bytes, UINT size)
{
    return lighting_shaders[slot].size == size && memcmp(bytes, lighting_shaders[slot].bytes, size) == 0;
}

static int lighting_match_vertex(const DWORD *bytes, UINT size)
{
    UINT i;
    for (i = 0; i < lighting_count; i++)
        if (lighting_shaders[i].kind == MOVABLE && lighting_bytes_match(i, bytes, size))
            return (int)i;
    return -1;
}

/* CoCFix removes the extra dot(c11,c11) from the movable lighting normalization.
 * Redirect the unique instruction to an existing zero lane. Skip D3D comments. */
static BOOL lighting_normalize(DWORD *bytes, UINT count)
{
    UINT i, hit = 0, matches = 0;
    DWORD zero = 0;
    for (i = 1; i < count;) {
        DWORD token = bytes[i];
        if (token == 0x0000FFFF)
            break;
        if ((token & 0xFFFF) == 0xFFFE) {
            i += 1 + ((token >> 16) & 0x7FFF);
            continue;
        }
        if (token == 0x08 && i + 3 < count && (bytes[i + 1] & 0x80000000) &&
            bytes[i + 2] == 0xA0E4000B && bytes[i + 3] == 0xA0E4000B) {
            hit = i;
            matches++;
        }
        if (!zero && token == 0x51 && i + 5 < count && (bytes[i + 1] & 0xF0001800) == 0xA0000000) {
            UINT lane;
            for (lane = 1; lane <= 3; lane++)
                if ((bytes[i + 2 + lane] & 0x7FFFFFFF) == 0) {
                    zero = 0xA0000000 | (lane * 0x55 << 16) | (bytes[i + 1] & 0x7FF);
                    break;
                }
        }
        i += token == 0x51 ? 6 : 1;
    }
    if (matches != 1 || !zero)
        return FALSE;
    bytes[hit + 2] = bytes[hit + 3] = zero;
    return TRUE;
}

/* D3DX buffers have the same x86 COM ABI as ID3DBlob. Use the compiler
 * shipped with the game, as CoCFix does for these shader sources. */
static HRESULT lighting_compile(int kind, ID3DBlob **code, ID3DBlob **errors)
{
    typedef HRESULT (WINAPI *AssembleShader)(LPCSTR, UINT, const D3D_SHADER_MACRO *, void *, DWORD, ID3DBlob **, ID3DBlob **);
    typedef HRESULT (WINAPI *CompileShader)(LPCSTR, UINT, const D3D_SHADER_MACRO *, void *, LPCSTR, LPCSTR,
                                             DWORD, ID3DBlob **, ID3DBlob **, IUnknown **);
    HMODULE compiler = GetModuleHandleW(L"d3dx9_28.dll");
    char strength[24];
    D3D_SHADER_MACRO macros[] = {
        { "RAMP_OVERRIDE", "0" }, { "SIGNED_NDL", "1" }, { "OVERBRIGHT", "1.0" }, { "SPECULAR", cfg.character_specular ? "1" : "0" },
        { "SPEC_POWER", "16.0" }, { "SPEC_STRENGTH", strength },
        { "HAS_SPEC", kind >= SKIN_SPEC ? "1" : "0" },
        { "HAS_DAMAGE", kind == SKIN_DAMAGE || kind == SKIN_SPEC_DAMAGE ? "1" : "0" },
        { NULL, NULL }
    };
    if (!compiler)
        return E_FAIL;
    sprintf_s(strength, sizeof(strength), "(%u.0 / 100.0)", cfg.character_specular);
    if (kind == LIGHTMAP || kind == LIGHTMAP_DETAIL) {
        const char *src = kind == LIGHTMAP ? kXboxLmapPsh : kXboxLmapDetailPsh;
        AssembleShader assemble = (AssembleShader)GetProcAddress(compiler, "D3DXAssembleShader");
        return assemble ? assemble(src, (UINT)strlen(src), macros, NULL, 0, code, errors) : E_FAIL;
    }
    {
        CompileShader compile = (CompileShader)GetProcAddress(compiler, "D3DXCompileShader");
        return compile ? compile(kXboxSkinningHlsl, sizeof(kXboxSkinningHlsl) - 1, macros, NULL,
                                 "main", "ps_2_0", 0, code, errors, NULL) : E_FAIL;
    }
}

/* GetFunction supplies a checked byte count. If any step fails the game keeps
 * the original shader object, including when a mod uses different bytecode. */
static HRESULT STDMETHODCALLTYPE lighting_hook_vs(IDirect3DDevice9 *dev, const DWORD *code, IDirect3DVertexShader9 **out)
{
    UINT size;
    DWORD bytes[32768 / sizeof(DWORD)];
    IDirect3DVertexShader9 *stock, *replacement = NULL;
    int slot;
    HRESULT hr = lighting_create_vs(dev, code, out);
    if (FAILED(hr) || !out || !(stock = *out) ||
        FAILED(IDirect3DVertexShader9_GetFunction(stock, NULL, &size)) || size > sizeof(bytes) ||
        FAILED(IDirect3DVertexShader9_GetFunction(stock, bytes, &size)))
        return hr;
    slot = lighting_match_vertex(bytes, size);
    if (slot < 0)
        return hr;
    if (lighting_normalize(bytes, size / sizeof(DWORD)) &&
        SUCCEEDED(lighting_create_vs(dev, bytes, &replacement)) && replacement) {
        IDirect3DVertexShader9_Release(stock);
        *out = replacement;
    }
    logm("Xbox lighting: %ls %s", lighting_shaders[slot].file, replacement ? "active" : "using PC shader");
    return hr;
}

static HRESULT STDMETHODCALLTYPE lighting_hook_ps(IDirect3DDevice9 *dev, const DWORD *code, IDirect3DPixelShader9 **out)
{
    UINT size;
    DWORD bytes[32768 / sizeof(DWORD)];
    IDirect3DPixelShader9 *stock, *replacement = NULL;
    ID3DBlob *compiled = NULL, *errors = NULL;
    int slot = lighting_take_pixel_file();
    HRESULT hr = lighting_create_ps(dev, code, out);
    BOOL characters = cfg.character_lighting == 2 || (cfg.character_lighting == 0 && cfg.xbox_lighting);
    if (slot < 0 || !(lighting_shaders[slot].kind >= SKIN ? characters : cfg.xbox_lighting) ||
        FAILED(hr) || !out || !(stock = *out) ||
        FAILED(IDirect3DPixelShader9_GetFunction(stock, NULL, &size)) || size > sizeof(bytes) ||
        FAILED(IDirect3DPixelShader9_GetFunction(stock, bytes, &size)))
        return hr;
    if (!lighting_bytes_match((UINT)slot, bytes, size)) {
        logm("Xbox lighting: %ls bytecode differs; using game shader", lighting_shaders[slot].file);
        return hr;
    }
    if (SUCCEEDED(lighting_compile(lighting_shaders[slot].kind, &compiled, &errors)) && compiled &&
        SUCCEEDED(lighting_create_ps(dev, (const DWORD *)compiled->lpVtbl->GetBufferPointer(compiled), &replacement)) && replacement) {
        IDirect3DPixelShader9_Release(stock);
        *out = replacement;
    }
    logm("Xbox lighting: %ls %s", lighting_shaders[slot].file, replacement ? "active" : "using PC shader");
    if (!replacement && errors)
        logm("Xbox lighting compiler: %.*s", (int)errors->lpVtbl->GetBufferSize(errors),
             (const char *)errors->lpVtbl->GetBufferPointer(errors));
    if (errors) errors->lpVtbl->Release(errors);
    if (compiled) compiled->lpVtbl->Release(compiled);
    return hr;
}

static void lighting_install(IDirect3DDevice9 *dev)
{
    if (lighting_pixel_file == TLS_OUT_OF_INDEXES)
        lighting_pixel_file = TlsAlloc();
    lighting_load_originals();
    if (lighting_count) {
        if (cfg.xbox_lighting)
            lighting_create_vs = (CreateShaderVS)patch_vtable(dev, 91, lighting_hook_vs);
        if (lighting_pixel_file != TLS_OUT_OF_INDEXES)
            lighting_create_ps = (CreateShaderPS)patch_vtable(dev, 106, lighting_hook_ps);
    }
}
