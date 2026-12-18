# System.Threading.ThreadPool shim (legacy UWP 15063)

`System.Net.Security` 4.3.2's Windows `SslStream` implementation needs
`System.Threading.WaitCallback` and `ThreadPool.QueueUserWorkItem`. The legacy
UAP 10.0.15063 / .NET Native 1.7 profile binds `WaitCallback` through a
type-forwarder that is not present in that closure, so ILC fails with
ILT0003/ILT0005.

`System.Threading.ThreadPool.dll` is a tiny assembly with the same identity as
the netstandard1.3 reference (`System.Threading.ThreadPool, Version=4.0.10.0,
Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a`; delay-signed with the ECMA
public key) implementing `WaitCallback` and queueing via `Task.Factory.StartNew`.
It is included as Content by the UWP app project. Source: `ThreadPoolShim.cs`;
public key: `ecma.pub`.

Provenance: built during the 2026-12-17 TLS feasibility probe in
`D:\DSH-Win10M-Lab\tls-probe` and copied here so the repository no longer
depends on the temporary lab. The binary is 4608 bytes; if rebuilding on a
different toolchain, keep the assembly identity above (delaysign with
`ecma.pub`) and verify with `AssemblyName.GetAssemblyName`.
