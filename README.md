# AWS IoT Temperature Sensor (Windows 11)

A small WPF desktop app that publishes a temperature value (0–100) to **AWS IoT Core**
over MQTT, authenticating with an **mTLS client certificate read from the Windows
certificate store**. A slider sets the value; a **Start/Stop** button controls publishing;
the value is sent every second (configurable).

- **Runtime:** .NET 8 (`net8.0-windows`), WPF
- **MQTT:** [MQTTnet](https://github.com/dotnet/MQTTnet), MQTT 3.1.1, QoS 1, TLS on port 8883
- **Auth:** X.509 client certificate from `CurrentUser\My`, located by **subject name**
- **Payload:** minimal JSON — `{"temperature":42}`

## Project layout

```
src/IotTempSensor/
├── appsettings.json            # configuration (git-ignored; copy from appsettings.sample.json)
├── App.xaml(.cs)               # WPF app entry
├── MainWindow.xaml(.cs)        # UI: value, slider, Start/Stop, status
├── Models/AppConfig.cs         # config model
├── Services/ConfigLoader.cs    # loads + validates appsettings.json
├── Services/CertificateResolver.cs  # finds the cert in the Windows store
├── Services/IotPublisher.cs    # MQTT connect / reconnect / publish
└── ViewModels/MainViewModel.cs # MVVM state + publish loop
```

## Configuration

Settings live in `src/IotTempSensor/appsettings.json` (copied next to the exe at build
time). A committed template is in [`appsettings.sample.json`](appsettings.sample.json).

```json
{
  "iot": {
    "endpoint": "xxxxxxxxxxxxx-ats.iot.eu-west-1.amazonaws.com",
    "port": 8883,
    "clientId": "win11-temp-sensor-01",
    "topic": "devices/temp-sensor-01/temperature",
    "qos": 1
  },
  "cert": {
    "storeLocation": "CurrentUser",
    "storeName": "My",
    "subjectName": "CN=temp-sensor-01"
  },
  "publish": { "intervalMs": 1000, "sendOnlyWhenConnected": true },
  "temperature": { "min": 0, "max": 100, "default": 20 }
}
```

| Key | Meaning |
|---|---|
| `iot.endpoint` | Your AWS IoT **ATS** data endpoint (`...-ats.iot.<region>.amazonaws.com`). Find via `aws iot describe-endpoint --endpoint-type iot:Data-ATS`. |
| `iot.clientId` | MQTT client id. Must match the `iot:Connect` resource in the device policy. |
| `iot.topic` | Topic to publish to. Must be allowed by `iot:Publish` in the policy. |
| `iot.qos` | 0, 1, or 2. Default 1 (at-least-once). |
| `cert.subjectName` | Subject of the client cert, e.g. `CN=temp-sensor-01` (full subject or just the CN). Must be **unique** in the store and have a **private key**. |
| `publish.intervalMs` | Send interval in milliseconds (1000 = once/second). |
| `publish.sendOnlyWhenConnected` | If true, skip ticks while disconnected instead of buffering. |
| `simulate` | If true, **don't** connect to AWS — log each payload to the status line instead. Lets you demo Start/publish with no certificate or endpoint. |
| `log.enabled` | If true, append every **sent** message to a file (both simulate and live mode). |
| `log.path` | Log file path. Empty = `sent-log.jsonl` **next to the .exe**. Relative paths resolve against the exe folder; absolute/`%ENV%` paths are used as-is. |

### Simulate mode

Set `"simulate": true` at the top of `appsettings.json` to run without AWS: clicking **Start**
skips certificate resolution and the MQTT connection, and each 1-second tick shows the payload
it *would* have sent in the status line, e.g. `[SIM #5] devices/... <- {"temperature":42}`.
Set it back to `false` for real publishing.

### Message log

With `log.enabled: true`, every message that is actually sent is appended as one JSON object
per line (JSON Lines) to `log.path` (default: `sent-log.jsonl` next to the executable).
This applies in both simulate and live mode, giving an audit trail of what went out:

```json
{"ts":"2026-11-27T14:32:07.123Z","topic":"devices/temp-sensor-01/temperature","temperature":42,"mode":"simulate"}
```

The `mode` field is `simulate` or `live`. The file is only appended to — delete it to reset.

Configuration is read **once at startup** — restart the app after editing it.

## Certificate setup

AWS issues the device certificate and private key as PEM files. Combine them into a
`.pfx` and import into the current user's **Personal** store so the private key travels
with the certificate.

```powershell
# 1) Combine the AWS-issued cert + key into a PFX (needs OpenSSL)
openssl pkcs12 -export -out device.pfx -inkey private.pem.key -in certificate.pem.crt

# 2) Import into CurrentUser\My (Personal)
Import-PfxCertificate -FilePath .\device.pfx -CertStoreLocation Cert:\CurrentUser\My
```

Confirm it is present with a private key, and note its subject:

```powershell
Get-ChildItem Cert:\CurrentUser\My | Select-Object Subject, Thumbprint, HasPrivateKey
```

Set `cert.subjectName` in `appsettings.json` to match the certificate's subject.

### Required AWS IoT policy

The certificate must be attached to an IoT **Thing/policy** that allows at least:

```json
{
  "Version": "2012-10-17",
  "Statement": [
    { "Effect": "Allow", "Action": "iot:Connect",
      "Resource": "arn:aws:iot:<region>:<account>:client/win11-temp-sensor-01" },
    { "Effect": "Allow", "Action": "iot:Publish",
      "Resource": "arn:aws:iot:<region>:<account>:topic/devices/temp-sensor-01/temperature" }
  ]
}
```

## Build & run

```powershell
dotnet build
dotnet run --project src/IotTempSensor
```

Or publish a self-contained single-file exe (no .NET install needed on the target):

```powershell
dotnet publish src/IotTempSensor -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Verify end-to-end

1. Import the device cert (above) and fill in `appsettings.json` (endpoint, clientId, topic, subjectName).
2. Run the app, move the slider, click **Start** — status should show **Connected**.
3. In the **AWS IoT console → MQTT test client**, subscribe to your topic and confirm
   `{"temperature":N}` arrives about once per second and tracks the slider.

## Status indicator

`Stopped` → `Connecting` → `Connected` while publishing. On a dropped connection it shows
`Reconnecting` and retries every 2 seconds. Configuration or certificate problems are shown
in a dialog and leave the app stopped so you can fix and retry.
