@echo off
rem スマホへの曲の受け渡し(QRコード)のための Windows の設定
rem ・ファイアウォールに「同じネットワーク内から TCP 8765-8774 への接続を許可」を追加
rem ・(確認のうえ)いまのネットワークを「プライベート」にする
net session >nul 2>&1
if errorlevel 1 (
  powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
  exit /b
)
echo ==================================================
echo  スマホへの曲の受け渡し : Windows の設定
echo ==================================================
echo.
echo [1] ファイアウォールの規則を追加します
echo     同じネットワーク内の機器から、ポート 8765-8774 への接続だけを許可します
netsh advfirewall firewall delete rule name="EmotionComposer Song Share" >nul 2>&1
netsh advfirewall firewall add rule name="EmotionComposer Song Share" dir=in action=allow protocol=TCP localport=8765-8774 remoteip=localsubnet profile=private,domain
echo.
echo [2] いまつないでいるネットワークを「プライベート」にしますか?
echo     自宅や、展示用に自分で持ち込んだルーターなど、信頼できるネットワークのときだけ Y を押してください
echo     カフェや駅などの公衆Wi-Fiでは N を押してください
choice /c YN /m "プライベートにする"
if errorlevel 2 goto done
powershell -NoProfile -Command "Get-NetConnectionProfile | Set-NetConnectionProfile -NetworkCategory Private"
:done
echo.
echo 完了しました。いまのネットワーク:
powershell -NoProfile -Command "Get-NetConnectionProfile | Format-Table InterfaceAlias,Name,NetworkCategory -AutoSize"
pause
