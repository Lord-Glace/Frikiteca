param(
 [string]$Jdk=$env:JAVA_HOME,
 [string]$Tools="$env:ANDROID_HOME\build-tools\35.0.0",
 [string]$Platform="$env:ANDROID_HOME\platforms\android-35",
 [string]$Build="$PSScriptRoot\build",
 [string]$Signing="$PSScriptRoot\signing"
)
$ErrorActionPreference='Stop'
function Invoke-BuildTool($program,[string[]]$arguments) {
 & $program @arguments
 if($LASTEXITCODE -ne 0){throw "Error en $program"}
}
New-Item -ItemType Directory -Force $Build,$Signing | Out-Null
$classes=Join-Path $Build ([guid]::NewGuid().ToString())
New-Item -ItemType Directory $classes | Out-Null
$jar="$Platform\android.jar"
$java="$Jdk\bin\java.exe"
$env:JAVA_HOME=$Jdk
Invoke-BuildTool "$Tools\aapt2.exe" @('compile','--dir',"$PSScriptRoot\res",'-o',"$Build\res.zip")
Invoke-BuildTool "$Tools\aapt2.exe" @('link','-A',"$PSScriptRoot/assets",'-o',"$Build\unsigned.apk",'-I',$jar,'--manifest',"$PSScriptRoot\AndroidManifest.xml","$Build\res.zip")
$source=(Get-ChildItem "$PSScriptRoot\src\*.java").FullName
Invoke-BuildTool "$Jdk\bin\javac.exe" (@('-encoding','UTF-8','-source','8','-target','8','-bootclasspath',"$jar;$Tools\core-lambda-stubs.jar",'-d',$classes)+$source)
Invoke-BuildTool "$Jdk\bin\jar.exe" @('cf',"$Build\app.jar",'-C',$classes,'.')
Invoke-BuildTool $java @('-cp',"$Tools\lib\d8.jar",'com.android.tools.r8.D8','--release','--min-api','26','--lib',$jar,'--output',$Build,"$Build\app.jar")
Invoke-BuildTool "$Jdk\bin\jar.exe" @('u0f',"$Build\unsigned.apk",'-C',$Build,'classes.dex')
Invoke-BuildTool "$Tools\zipalign.exe" @('-f','-p','4',"$Build\unsigned.apk","$Build\aligned.apk")
$key="$Signing\frikiteca.p12"
$pw="$Signing\password.dpapi"
try{
 if(!(Test-Path $pw)){
  if(Test-Path $key){throw 'Falta la contraseña de firma'}
  $bytes=New-Object byte[] 32
  [Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
  ConvertTo-SecureString ([Convert]::ToBase64String($bytes)) -AsPlainText -Force | ConvertFrom-SecureString | Set-Content $pw
 }
 $secure=Get-Content $pw | ConvertTo-SecureString
 $env:FRIKI_SIGN=([PSCredential]::new('local',$secure)).GetNetworkCredential().Password
 if(!(Test-Path $key)){
  Invoke-BuildTool "$Jdk\bin\keytool.exe" @('-genkeypair','-keystore',$key,'-storetype','PKCS12','-storepass:env','FRIKI_SIGN','-alias','frikiteca','-keyalg','RSA','-keysize','3072','-validity','10000','-dname','CN=Frikiteca')
 }
 Invoke-BuildTool $java @('-jar',"$Tools\lib\apksigner.jar",'sign','--ks',$key,'--ks-pass','env:FRIKI_SIGN','--out',"$Build\Frikiteca.apk","$Build\aligned.apk")
}finally{Remove-Item Env:FRIKI_SIGN -ErrorAction SilentlyContinue}
Invoke-BuildTool $java @('-jar',"$Tools\lib\apksigner.jar",'verify','--verbose',"$Build\Frikiteca.apk")
