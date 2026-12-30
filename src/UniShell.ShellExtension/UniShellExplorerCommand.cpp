// UniShell Windows 11 File Explorer App Extension (IExplorerCommand COM DLL)
// Copyright (c) by agentech - Developed by agentos

#define UNICODE
#define _UNICODE
#define WIN32_LEAN_AND_MEAN

#include <windows.h>
#include <shobjidl.h>
#include <shlguid.h>
#include <shlwapi.h>
#include <ocidl.h>
#include <atomic>
#include <new>
#include <string>

// {A7E3C914-5B28-4D1F-9E62-8C4A1F7D2E90}
static const CLSID CLSID_UniShellExplorerCommand =
    { 0xa7e3c914, 0x5b28, 0x4d1f, { 0x9e, 0x62, 0x8c, 0x4a, 0x1f, 0x7d, 0x2e, 0x90 } };

static HMODULE g_hModule = nullptr;
static std::atomic<long> g_dllRefCount{ 0 };

static std::wstring GetModuleDirectory()
{
    wchar_t buf[MAX_PATH * 4]{};
    DWORD len = GetModuleFileNameW(g_hModule, buf, static_cast<DWORD>(std::size(buf)));
    if (len == 0)
    {
        return L"";
    }
    PathRemoveFileSpecW(buf);
    return std::wstring(buf);
}

static HRESULT AllocCoTaskString(const std::wstring& src, PWSTR* outStr)
{
    if (!outStr)
    {
        return E_POINTER;
    }
    size_t bytes = (src.size() + 1) * sizeof(wchar_t);
    PWSTR mem = static_cast<PWSTR>(CoTaskMemAlloc(bytes));
    if (!mem)
    {
        *outStr = nullptr;
        return E_OUTOFMEMORY;
    }
    memcpy(mem, src.c_str(), bytes);
    *outStr = mem;
    return S_OK;
}

class UniShellExplorerCommand final : public IExplorerCommand, public IObjectWithSite
{
public:
    UniShellExplorerCommand()
    {
        g_dllRefCount.fetch_add(1);
    }

    ~UniShellExplorerCommand()
    {
        if (_site)
        {
            _site->Release();
            _site = nullptr;
        }
        g_dllRefCount.fetch_sub(1);
    }

    // IUnknown
    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override
    {
        if (!ppv)
        {
            return E_POINTER;
        }
        if (IsEqualIID(riid, IID_IUnknown) || IsEqualIID(riid, IID_IExplorerCommand))
        {
            *ppv = static_cast<IExplorerCommand*>(this);
            AddRef();
            return S_OK;
        }
        if (IsEqualIID(riid, IID_IObjectWithSite))
        {
            *ppv = static_cast<IObjectWithSite*>(this);
            AddRef();
            return S_OK;
        }
        *ppv = nullptr;
        return E_NOINTERFACE;
    }

    IFACEMETHODIMP_(ULONG) AddRef() override
    {
        return static_cast<ULONG>(_refCount.fetch_add(1) + 1);
    }

    IFACEMETHODIMP_(ULONG) Release() override
    {
        long count = _refCount.fetch_sub(1) - 1;
        if (count == 0)
        {
            delete this;
        }
        return static_cast<ULONG>(count);
    }

    // IObjectWithSite
    IFACEMETHODIMP SetSite(IUnknown* pUnkSite) override
    {
        if (_site)
        {
            _site->Release();
            _site = nullptr;
        }
        if (pUnkSite)
        {
            _site = pUnkSite;
            _site->AddRef();
        }
        return S_OK;
    }

    IFACEMETHODIMP GetSite(REFIID riid, void** ppvSite) override
    {
        if (!ppvSite)
        {
            return E_POINTER;
        }
        *ppvSite = nullptr;
        if (!_site)
        {
            return E_FAIL;
        }
        return _site->QueryInterface(riid, ppvSite);
    }

    // IExplorerCommand
    IFACEMETHODIMP GetTitle(IShellItemArray* /*psiItemArray*/, LPWSTR* ppszName) override
    {
        return AllocCoTaskString(L"Open in UniShell", ppszName);
    }

    IFACEMETHODIMP GetIcon(IShellItemArray* /*psiItemArray*/, LPWSTR* ppszIcon) override
    {
        std::wstring dir = GetModuleDirectory();
        std::wstring icoFile = dir + L"\\Assets\\UniShell.ico";
        std::wstring iconPath = (GetFileAttributesW(icoFile.c_str()) != INVALID_FILE_ATTRIBUTES)
            ? (icoFile + L",0")
            : (dir + L"\\UniShell.App.exe,0");
        return AllocCoTaskString(iconPath, ppszIcon);
    }

    IFACEMETHODIMP GetToolTip(IShellItemArray* /*psiItemArray*/, LPWSTR* ppszInfotip) override
    {
        return AllocCoTaskString(L"Open folder in UniShell (PowerShell Unicode & Khmer)", ppszInfotip);
    }

    IFACEMETHODIMP GetCanonicalName(GUID* pguidCommandName) override
    {
        if (!pguidCommandName)
        {
            return E_POINTER;
        }
        *pguidCommandName = CLSID_UniShellExplorerCommand;
        return S_OK;
    }

    IFACEMETHODIMP GetState(IShellItemArray* /*psiItemArray*/, BOOL /*fOkToBeSlow*/, EXPCMDSTATE* pCmdState) override
    {
        if (!pCmdState)
        {
            return E_POINTER;
        }
        *pCmdState = ECS_ENABLED;
        return S_OK;
    }

    IFACEMETHODIMP Invoke(IShellItemArray* psiItemArray, IBindCtx* /*pbc*/) override
    {
        std::wstring targetDir = ResolveTargetDirectory(psiItemArray);

        std::wstring dir = GetModuleDirectory();
        std::wstring exePath = dir + L"\\UniShell.App.exe";
        std::wstring cmdLine = L"\"" + exePath + L"\"";
        if (!targetDir.empty())
        {
            std::wstring quotedDir = targetDir;
            // Escape trailing backslash so CommandLineToArgvW does not treat \" as a literal quote (e.g. "C:\")
            if (!quotedDir.empty() && quotedDir.back() == L'\\')
            {
                quotedDir += L'\\';
            }
            cmdLine += L" --cwd \"" + quotedDir + L"\"";
        }

        STARTUPINFOW si{};
        si.cb = sizeof(si);
        PROCESS_INFORMATION pi{};

        std::wstring mutableCmd = cmdLine;
        if (CreateProcessW(
                exePath.c_str(),
                mutableCmd.data(),
                nullptr,
                nullptr,
                FALSE,
                0,
                nullptr,
                targetDir.empty() ? dir.c_str() : targetDir.c_str(),
                &si,
                &pi))
        {
            CloseHandle(pi.hThread);
            CloseHandle(pi.hProcess);
            return S_OK;
        }

        return HRESULT_FROM_WIN32(GetLastError());
    }

    IFACEMETHODIMP GetFlags(EXPCMDFLAGS* pFlags) override
    {
        if (!pFlags)
        {
            return E_POINTER;
        }
        *pFlags = ECF_DEFAULT;
        return S_OK;
    }

    IFACEMETHODIMP EnumSubCommands(IEnumExplorerCommand** ppEnum) override
    {
        if (!ppEnum)
        {
            return E_POINTER;
        }
        *ppEnum = nullptr;
        return E_NOTIMPL;
    }

private:
    std::wstring ResolveTargetDirectory(IShellItemArray* psiItemArray) const
    {
        if (psiItemArray)
        {
            DWORD count = 0;
            if (SUCCEEDED(psiItemArray->GetCount(&count)) && count > 0)
            {
                IShellItem* item = nullptr;
                if (SUCCEEDED(psiItemArray->GetItemAt(0, &item)) && item)
                {
                    PWSTR path = nullptr;
                    if (SUCCEEDED(item->GetDisplayName(SIGDN_FILESYSPATH, &path)) && path)
                    {
                        std::wstring result(path);
                        CoTaskMemFree(path);
                        item->Release();
                        return result;
                    }
                    item->Release();
                }
            }
        }

        // Fallback via IObjectWithSite for Directory\Background or Desktop when psiItemArray is empty
        if (_site)
        {
            IServiceProvider* sp = nullptr;
            if (SUCCEEDED(_site->QueryInterface(IID_IServiceProvider, reinterpret_cast<void**>(&sp))) && sp)
            {
                IShellBrowser* browser = nullptr;
                if (SUCCEEDED(sp->QueryService(SID_STopLevelBrowser, IID_IShellBrowser, reinterpret_cast<void**>(&browser))) && browser)
                {
                    IShellView* view = nullptr;
                    if (SUCCEEDED(browser->QueryActiveShellView(&view)) && view)
                    {
                        IFolderView* folderView = nullptr;
                        if (SUCCEEDED(view->QueryInterface(IID_IFolderView, reinterpret_cast<void**>(&folderView))) && folderView)
                        {
                            IShellItem* folderItem = nullptr;
                            if (SUCCEEDED(folderView->GetFolder(IID_IShellItem, reinterpret_cast<void**>(&folderItem))) && folderItem)
                            {
                                PWSTR path = nullptr;
                                if (SUCCEEDED(folderItem->GetDisplayName(SIGDN_FILESYSPATH, &path)) && path)
                                {
                                    std::wstring result(path);
                                    CoTaskMemFree(path);
                                    folderItem->Release();
                                    folderView->Release();
                                    view->Release();
                                    browser->Release();
                                    sp->Release();
                                    return result;
                                }
                                folderItem->Release();
                            }
                            folderView->Release();
                        }
                        view->Release();
                    }
                    browser->Release();
                }
                sp->Release();
            }
        }

        return L"";
    }

    std::atomic<long> _refCount{ 1 };
    IUnknown* _site{ nullptr };
};

class UniShellClassFactory final : public IClassFactory
{
public:
    UniShellClassFactory()
    {
        g_dllRefCount.fetch_add(1);
    }

    ~UniShellClassFactory()
    {
        g_dllRefCount.fetch_sub(1);
    }

    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override
    {
        if (!ppv)
        {
            return E_POINTER;
        }
        if (IsEqualIID(riid, IID_IUnknown) || IsEqualIID(riid, IID_IClassFactory))
        {
            *ppv = static_cast<IClassFactory*>(this);
            AddRef();
            return S_OK;
        }
        *ppv = nullptr;
        return E_NOINTERFACE;
    }

    IFACEMETHODIMP_(ULONG) AddRef() override
    {
        return static_cast<ULONG>(_refCount.fetch_add(1) + 1);
    }

    IFACEMETHODIMP_(ULONG) Release() override
    {
        long count = _refCount.fetch_sub(1) - 1;
        if (count == 0)
        {
            delete this;
        }
        return static_cast<ULONG>(count);
    }

    IFACEMETHODIMP CreateInstance(IUnknown* pUnkOuter, REFIID riid, void** ppv) override
    {
        if (pUnkOuter)
        {
            return CLASS_E_NOAGGREGATION;
        }
        auto* cmd = new (std::nothrow) UniShellExplorerCommand();
        if (!cmd)
        {
            return E_OUTOFMEMORY;
        }
        HRESULT hr = cmd->QueryInterface(riid, ppv);
        cmd->Release();
        return hr;
    }

    IFACEMETHODIMP LockServer(BOOL fLock) override
    {
        if (fLock)
        {
            g_dllRefCount.fetch_add(1);
        }
        else
        {
            g_dllRefCount.fetch_sub(1);
        }
        return S_OK;
    }

private:
    std::atomic<long> _refCount{ 1 };
};

extern "C" BOOL WINAPI DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID /*lpvReserved*/)
{
    if (fdwReason == DLL_PROCESS_ATTACH)
    {
        g_hModule = hinstDLL;
        DisableThreadLibraryCalls(hinstDLL);
    }
    return TRUE;
}

extern "C" HRESULT STDAPICALLTYPE DllGetClassObject(REFCLSID rclsid, REFIID riid, LPVOID* ppv)
{
    if (!ppv)
    {
        return E_POINTER;
    }
    if (!IsEqualCLSID(rclsid, CLSID_UniShellExplorerCommand))
    {
        *ppv = nullptr;
        return CLASS_E_CLASSNOTAVAILABLE;
    }

    auto* factory = new (std::nothrow) UniShellClassFactory();
    if (!factory)
    {
        return E_OUTOFMEMORY;
    }

    HRESULT hr = factory->QueryInterface(riid, ppv);
    factory->Release();
    return hr;
}

extern "C" HRESULT STDAPICALLTYPE DllCanUnloadNow()
{
    return g_dllRefCount.load() == 0 ? S_OK : S_FALSE;
}
