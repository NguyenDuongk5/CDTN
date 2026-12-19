#define UNICODE
#define _UNICODE
#include <windows.h>
#include <sspi.h>
#include <schannel.h>
#include <security.h>
#include <iostream>
#include <iomanip>
#include <string>

// The SDK hides SCH_CREDENTIALS behind SCHANNEL_USE_BLACKLISTS.  These local
// declarations mirror the Windows SDK layout while keeping all optional
// pointer fields null (no client certificate or private key is supplied).
struct TLS_PARAMETERS_LOCAL
{
    DWORD cAlpnIds;
    PVOID rgstrAlpnIds;
    DWORD grbitDisabledProtocols;
    DWORD cDisabledCrypto;
    PVOID pDisabledCrypto;
    DWORD dwFlags;
};

struct SCH_CREDENTIALS_LOCAL
{
    DWORD dwVersion;
    DWORD dwCredFormat;
    DWORD cCreds;
    PCCERT_CONTEXT* paCred;
    HCERTSTORE hRootStore;
    DWORD cMappers;
    PVOID aphMappers;
    DWORD dwSessionLifespan;
    DWORD dwFlags;
    DWORD cTlsParameters;
    TLS_PARAMETERS_LOCAL* pTlsParameters;
};

static void printStatus(const wchar_t* label, SECURITY_STATUS s, const CredHandle& h)
{
    std::wcout << label << L"=0x" << std::hex << std::uppercase
               << static_cast<unsigned long>(s) << std::dec
               << L" HANDLE_NONZERO=" << ((h.dwLower != 0 || h.dwUpper != 0) ? L"True" : L"False")
               << L"\n";
}

static SECURITY_STATUS acquire(void* authData, const wchar_t* label)
{
    CredHandle handle{};
    TimeStamp expiry{};
    SECURITY_STATUS status = AcquireCredentialsHandleW(
        nullptr,
        const_cast<SEC_WCHAR*>(UNISP_NAME_W),
        SECPKG_CRED_OUTBOUND,
        nullptr,
        authData,
        nullptr,
        nullptr,
        &handle,
        &expiry);
    printStatus(label, status, handle);
    if (status == SEC_E_OK)
    {
        auto freeStatus = FreeCredentialsHandle(&handle);
        std::wcout << label << L"_FREE=0x" << std::hex << std::uppercase
                   << static_cast<unsigned long>(freeStatus) << std::dec << L"\n";
    }
    return status;
}

static void enumeratePackages()
{
    ULONG count = 0;
    PSecPkgInfoW info = nullptr;
    SECURITY_STATUS status = EnumerateSecurityPackagesW(&count, &info);
    std::wcout << L"ENUM_STATUS=0x" << std::hex << std::uppercase
               << static_cast<unsigned long>(status) << std::dec
               << L" COUNT=" << count << L"\n";
    bool found = false;
    if (status == SEC_E_OK && info != nullptr)
    {
        for (ULONG i = 0; i < count; ++i)
        {
            std::wstring name = info[i].Name ? info[i].Name : L"";
            if (name == UNISP_NAME_W || name == L"UNISP_NAME")
            {
                found = true;
                std::wcout << L"UNISP_FOUND=True NAME=" << name
                           << L" CAPS=0x" << std::hex << std::uppercase << info[i].fCapabilities
                           << std::dec << L" VERSION=" << info[i].wVersion
                           << L" RPCAP=" << info[i].cbMaxToken << L"\n";
            }
        }
        FreeContextBuffer(info);
    }
    std::wcout << L"UNISP_FOUND=" << (found ? L"True" : L"False") << L"\n";
}

int wmain()
{
    std::wcout << L"ARCH=" << (sizeof(void*) == 8 ? L"X64" : L"X86")
               << L" OS=";
    OSVERSIONINFOW os{ sizeof(os) };
    if (GetVersionExW(&os))
        std::wcout << os.dwMajorVersion << L"." << os.dwMinorVersion << L"." << os.dwBuildNumber;
    std::wcout << L"\n";

    wchar_t identity[512]{};
    DWORD identityLength = static_cast<DWORD>(std::size(identity));
    if (GetUserNameW(identity, &identityLength))
        std::wcout << L"IDENTITY=" << identity << L"\n";

    enumeratePackages();

    acquire(nullptr, L"NULL_AUTH_DATA");

    SCHANNEL_CRED legacy{};
    legacy.dwVersion = SCHANNEL_CRED_VERSION;
    legacy.cCreds = 0;
    legacy.paCred = nullptr;
    legacy.hRootStore = nullptr;
    legacy.grbitEnabledProtocols = SP_PROT_TLS1_2_CLIENT;
    acquire(&legacy, L"SCHANNEL_CRED_TLS12");

    TLS_PARAMETERS_LOCAL tls13Parameters{};
    tls13Parameters.grbitDisabledProtocols = SP_PROT_TLS1_2_CLIENT;
    SCH_CREDENTIALS_LOCAL modern{};
    modern.dwVersion = SCH_CREDENTIALS_VERSION;
    modern.dwCredFormat = SCH_CRED_FORMAT_CERT_CONTEXT;
    modern.cCreds = 0;
    modern.paCred = nullptr;
    modern.hRootStore = nullptr;
    modern.cTlsParameters = 1;
    modern.pTlsParameters = &tls13Parameters;
    acquire(&modern, L"SCH_CREDENTIALS_TLS13");
    return 0;
}
