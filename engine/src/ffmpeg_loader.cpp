// windows loads the engine into its own processes (dllhost.exe, explorer.exe), whose dll search
// path does not include the folder the engine is installed in. ffmpeg is therefore delay-loaded
// and every ffmpeg dll is opened by its full path inside that folder. this also keeps a same-named
// dll elsewhere on the search path from being picked up instead.

#include "ffmpeg_loader.h"

#include "build_info.h"

#include <delayimp.h>
#include <wil/result.h>
#include <wil/stl.h>
#include <wil/win32_helpers.h>

#include <string>

extern "C" {
#include <libavutil/log.h>
}

extern "C" IMAGE_DOS_HEADER __ImageBase;

namespace skyggn {

namespace {

std::wstring engine_folder() {
    auto path = wil::GetModuleFileNameW<std::wstring>(engine_module());
    path.resize(path.find_last_of(L'\\') + 1);
    return path;
}

// an ffmpeg dll from the engine's folder; nullptr when it is not there
HMODULE load_beside_engine(const char* dll) {
    std::wstring path = engine_folder();
    for (const char* c = dll; *c; ++c) {
        path.push_back(static_cast<wchar_t>(*c));  // dll names in import tables are ascii
    }
    // LOAD_WITH_ALTERED_SEARCH_PATH makes the dll's own dependencies (avcodec needs swresample)
    // resolve from the same folder.
    return LoadLibraryExW(path.c_str(), nullptr, LOAD_WITH_ALTERED_SEARCH_PATH);
}

FARPROC WINAPI delay_load_hook(unsigned notification, PDelayLoadInfo info) {
    if (notification != dliNotePreLoadLibrary) {
        return nullptr;
    }
    HMODULE module = load_beside_engine(info->szDll);
    if (!module) {
        // a null here sent the delay-load helper to the default search path, where a same-named
        // dll of another program could load
        RaiseException(VcppException(ERROR_SEVERITY_ERROR, ERROR_MOD_NOT_FOUND), 0, 0, nullptr);
    }
    return reinterpret_cast<FARPROC>(module);
}

bool is_delay_load_failure(DWORD code) {
    return code == VcppException(ERROR_SEVERITY_ERROR, ERROR_MOD_NOT_FOUND) ||
           code == VcppException(ERROR_SEVERITY_ERROR, ERROR_PROC_NOT_FOUND);
}

// the delay-load helper reports a missing dll or function as a structured exception, which c++
// catch blocks (/EHsc) do not catch: a missing ffmpeg dll ended the whole process. no c++ objects
// here, as __try requires.
HRESULT load_all_imports(const char* dll) {
    __try {
        return __HrLoadAllImportsForDll(dll);
    } __except (is_delay_load_failure(GetExceptionCode()) ? EXCEPTION_EXECUTE_HANDLER : EXCEPTION_CONTINUE_SEARCH) {
        return HRESULT_FROM_WIN32(GetExceptionCode() & 0xffff);
    }
}

}  // namespace

HMODULE engine_module() {
    return reinterpret_cast<HMODULE>(&__ImageBase);
}

HRESULT load_ffmpeg() {
    static const HRESULT result = [] {
        for (const char* dll : kFfmpegDlls) {
            RETURN_IF_FAILED(load_all_imports(dll));
        }
        av_log_set_level(AV_LOG_QUIET);
        return S_OK;
    }();
    return result;
}

}  // namespace skyggn

extern "C" const PfnDliHook __pfnDliNotifyHook2 = skyggn::delay_load_hook;
