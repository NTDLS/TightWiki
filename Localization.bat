@echo off

set path=%path%;C:\Program Files\NetworkDLS\LocalizationScan

REM The "TranslationAdditions" project inserts extra phrases into the translation database that do not come
REM 	from the normal places (Localize[""]).
dotnet publish .\TranslationAdditions -c Release -o publish\TranslationAdditions --runtime win-x64 --self-contained false
publish\TranslationAdditions\TranslationAdditions.exe "."

LocalizationScan.exe "." "TightWiki" 16

pause
