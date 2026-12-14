# AcumaticaLockoutLog

A free Acumatica customisation that records **who** scheduled or stopped a maintenance lockout, and when.

## Why

On **Apply Updates (SM203510)**, **Schedule Maintenance** locks users out of the site at a set time, and **Stop
Maintenance** cancels the lockout. Acumatica does not record who did either. When a site is locked unexpectedly, there
is no way to tell who scheduled it.

## What it does

When **Schedule Maintenance** or **Stop Maintenance** changes the lockout, it writes one entry to **System Events** in
**System Monitor (SM201530)**:

| Column | Shows |
|---|---|
| Level | Warning |
| Source | System |
| Event | Lockout scheduled, Lockout stopped or Lockout changed |
| Screen ID | SM.20.35.10 (Apply Updates) |
| User | the person who pressed the button |
| Message | what happened, as in the examples below |

```
Lockout scheduled by matt.brown for 14/12/2026 20:00 (20:00 UTC), all instances: Upgrade to 26.101.0300
Lockout for 14/12/2026 20:00 (20:00 UTC), all instances, stopped by matt.brown. Its reason was: Upgrade to 26.101.0300
```

The time is shown in the user's time zone and date format (their locale), followed by UTC; a user with a US locale
sees `12/14/2026 8:00 PM (8:00 PM UTC)`. The message says whether the lockout covers this instance
only, all instances, or both.

The same line goes to the request trace (Apply Updates, **Settings > Trace**), starting `AcumaticaLockoutLog |`.

Nothing is logged if:
- the Schedule Maintenance dialog is cancelled;
- a lockout already exists ("The scheduled lockout already exists.");
- the lockout did not change.

## What it does not do

- It does not change how the lockout works. Both buttons keep their names, permissions and questions. If the logging
  fails, the lockout still goes ahead and the failure is written to the trace.
- It does not record lockouts made any other way than these two buttons.
- It does not send an email. For one, set up a business event on a generic inquiry over System Events.

## Requirements

- Acumatica **2026 R1** or **2026 R2**, with a release for each:

  | Acumatica | Release | Built against |
  |---|---|---|
  | 2026 R1 | [1.0.1 for Acumatica 2026 R1](../../releases/tag/v1.0.1) | build 26.101.0225 |
  | 2026 R2 | [1.0.1 for Acumatica 2026 R2](../../releases/tag/v1.0.1-2026R2) | build 26.200.0334 |

  Versions before 2026 R1 are not supported.
- Permission to import and publish customisation projects.

## Installing

1. Download `AcumaticaLockoutLog.zip` from the release for your Acumatica version (see Requirements). Keep the file
   name: the customisation project takes its name from it.
2. **Customization Projects (SM204505)**: **Import** the zip.
3. Tick it together with the projects already published, and **Publish**.

There is no database change and no new screen. To remove it, unpublish AcumaticaLockoutLog.

## Building from source

Build the project against an Acumatica site of the target version (the .NET SDK is needed):

```powershell
dotnet build AcumaticaLockoutLog.csproj -c Release -p:AcumaticaSitePath="C:\Acumatica ERP\<your site>"
```

To make a customisation package, zip `bin\Release\net48\AcumaticaLockoutLog.dll` as `Bin/AcumaticaLockoutLog.dll`
together with this `project.xml`, and name the zip `AcumaticaLockoutLog.zip` (for 2026 R2, `product-version="26.200"`):

```xml
<Customization level="" description="AcumaticaLockoutLog: records who scheduled or stopped a lockout on Apply Updates, in System Events" product-version="26.101">
    <File AppRelativePath="Bin\AcumaticaLockoutLog.dll" />
</Customization>
```

- `src\UpdateMaintLockoutLogExt.cs`: the graph extension on Apply Updates. It wraps the two actions, reads the lockout
  before and after, and writes to System Events through Acumatica's injected `ILoggerFactory`.
- `src\LockoutLogMessages.cs`: the wording, and the rule for whether the lockout changed.

## Licence

MIT, see [LICENSE](LICENSE). Made by Cedar Bay. Not affiliated with or endorsed by Acumatica; Acumatica is a trademark
of Acumatica, Inc.
