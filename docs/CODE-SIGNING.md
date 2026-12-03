# Code signing Pyramid 3D

The Windows installer, its uninstaller and the game EXE are signed with
**Azure Artifact Signing** (the service formerly called Trusted Signing).
`Installer\build-installer.ps1` signs automatically once `Installer\signing.json`
exists on the build PC. The helper functions are in `Installer\signing.ps1`.

## Why Artifact Signing

| Option | Cost | Who | Notes |
| --- | --- | --- | --- |
| Azure Artifact Signing, Basic | about $9.99 a month (5,000 signatures) | Organizations in the US, Canada, EU, UK and some other countries; individuals in the US or Canada only | No hardware token. Certificates last 3 days and are renewed for you, so every signature is timestamped. |
| OV certificate from a CA | about $150 to $500 a year | Anyone | Since June 2023 the key must sit on a hardware token or cloud HSM, which makes builds clumsier. |
| EV certificate | $400 or more a year | Registered organizations | Since 2024 EV no longer skips SmartScreen; it behaves like OV. Not worth paying for to avoid the warning. |

**About SmartScreen:** no certificate removes the warning on day one. Signing
gives the installer a verified publisher ("DigitalRCS" instead of "Unknown
publisher"), and SmartScreen reputation then builds as people download and run
signed releases. Reputation attaches to the signing identity, so keep signing
every release with the same certificate profile and it carries over to new
versions. Expect a few hundred clean installs, or a few weeks, before the
warning stops appearing.

## One-time Azure setup (portal)

Do these steps yourself in the Azure portal.

1. **Subscription.** You need a paid (pay-as-you-go) subscription. Free, trial
   and sponsored subscriptions are refused.
2. **Register the resource provider.** Subscriptions > your subscription >
   Settings > Resource providers > `Microsoft.CodeSigning` > Register.
3. **Create the account.** Search for "Artifact Signing Accounts" > Create.
   - Resource group: e.g. `rg-pyramid-signing`.
   - Account name: 3 to 24 letters/digits, globally unique, e.g. `digitalrcssign`.
   - Region: East US (endpoint `https://eus.codesigning.azure.net`). The
     endpoint in `signing.json` must match the region you pick.
   - Pricing tier: **Basic**. Billing starts when the account is created.
4. **Give yourself the identity role.** On the account: Access control (IAM) >
   Add role assignment > **Artifact Signing Identity Verifier** > your user.
   Without it the "New identity" button stays grey.
5. **Identity validation.** On the account: Identity validations > New identity > Public.
   Pyramid 3D uses the **Individual** path (DigitalRCS is not a registered
   business), so the signature reads "Daniel Roberts" while the installer's
   publisher field still says DigitalRCS.
   - **Organization (recommended if DigitalRCS is a registered business).**
     The certificate then reads "DigitalRCS", matching the installer's
     publisher. You need the legal name, a website on the company domain, a
     primary email that is a monitored personal mailbox on that domain (not a
     shared one), the business identifier and address, and registration and
     domain documents issued within the last 12 months.
   - **Individual.** Only in the US or Canada, and only when the subscription's
     billing account type is "Individual" (Cost Management + Billing >
     Properties). The certificate then shows your legal name, which must match
     your government ID. Verification runs through Microsoft Authenticator
     with a photo ID and a recent proof of address.
   - Validation can take from 1 to 30 business days. Status goes In Progress >
     (Action Required) > Completed.
6. **Certificate profile.** When the validation is Completed: Certificate
   profiles > Create > **Public Trust** > a name such as `pyramid3d` > pick the
   validated identity.
7. **Give yourself the signing role.** Access control (IAM) > Add role
   assignment > **Artifact Signing Certificate Profile Signer** > your user.

## One-time setup on the build PC

```powershell
winget install -e --id Microsoft.Azure.ArtifactSigningClientTools
winget install -e --id Microsoft.AzureCLI
az login
```

The client tools bring the signing dlib (and need the .NET 8 runtime and the
VC++ redistributable, which winget installs if they are missing). The Windows
SDK signtool 10.0.22621.755 or newer is required; this PC has 10.0.26100.

Then create the settings file from the template and fill in the account,
profile and endpoint:

```powershell
Copy-Item Installer\signing.example.json Installer\signing.json
notepad Installer\signing.json
```

`signing.json` is git-ignored. It holds no secret, only names; sign-in comes
from `az login`. The `ExcludeCredentials` list makes the dlib use only the
Azure CLI sign-in, which is quicker and avoids surprises from other cached
credentials. If you later sign from somewhere else (for example a managed
identity in CI), remove that credential type from the list.

Check the setup:

```powershell
. .\Installer\signing.ps1; Test-CodeSigning
```

## Building

```powershell
.\Installer\build-installer.ps1            # build, sign, package
.\Installer\build-installer.ps1 -Release   # same, then publish the GitHub release
.\Installer\build-installer.ps1 -NoSign    # unsigned local build
```

The script signs, in order:

1. `Builds\Windows\Pyramid3D.exe` and any other unsigned native DLL of ours
   (such as `lib_burst_generated.dll`). Unity's and NVIDIA's own binaries are
   already signed and are skipped.
2. The uninstaller and `Pyramid3D-Setup-<version>.exe`, signed by Inno Setup
   through its `SignTool=pyramid` directive.

Every signature is checked with `Get-AuthenticodeSignature` afterwards.
`-Release` refuses to publish an unsigned installer unless `-AllowUnsigned` is
given.

For the Steam build, sign the folder before uploading the depot:

```powershell
. .\Installer\signing.ps1; Invoke-GameSigning .\Builds\Steam
```

## Troubleshooting

- **403 or `SignerSign()` failed:** the endpoint does not match the account's
  region, or your user lacks the Certificate Profile Signer role (role changes
  can take a few minutes), or `az login` has expired.
- **Dlib not found:** set `PYRAMID_SIGNING_DLIB` to the x64
  `Azure.CodeSigning.Dlib.dll`.
- **Signature valid locally but SmartScreen still warns:** expected for new
  releases until reputation builds; see above.
