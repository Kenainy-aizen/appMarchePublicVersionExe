; =============================================================
;  Installateur Windows de SIGMP Offline (NSIS 3, Unicode)
; -------------------------------------------------------------
;  Produit :  SIGMPOffline-<version>-Setup-win-x64.exe
;  Effets  :  installation dans Program Files, raccourci sur le
;             Bureau et dans le menu Démarrer (donc visible dans
;             la liste des applications et la recherche Windows),
;             entrée « Applications et fonctionnalités ».
;
;  Compilation (depuis la racine du dépôt) :
;    makensis -DPRODUCTVERSION=0.1.0 \
;             -DPUBLISHDIR=publish/win-x64 \
;             -DOUTFILE=publish/SIGMPOffline-0.1.0-Setup-win-x64.exe \
;             installer/SIGMPOffline.nsi
;
;  Voir scripts/build-windows.sh pour la publication complète.
; =============================================================

Unicode true

; ---------- Paramètres surchargeables à la compilation ----------
!ifndef PRODUCTVERSION
  !define PRODUCTVERSION "0.1.0"
!endif
!ifndef PUBLISHDIR
  !define PUBLISHDIR "publish/win-x64"
!endif
!ifndef OUTFILE
  !define OUTFILE "publish/SIGMPOffline-${PRODUCTVERSION}-Setup-win-x64.exe"
!endif
!ifndef ICONFILE
  !define ICONFILE "src/SIGMPOffline.Desktop/Assets/sigmp.ico"
!endif

; ---------- Identité du produit ----------
!define APPNAME      "SIGMP Offline"
!define APPEXE       "SIGMPOffline.Desktop.exe"
!define README       "LISEZ-MOI.txt"
!define COMPANY      "PRMP"
!define APPDESC      "Gestion des marchés publics — application hors-ligne"
!define APPKEY       "Software\SIGMP Offline"
!define UNINSTKEY    "Software\Microsoft\Windows\CurrentVersion\Uninstall\SIGMPOffline"

Name "${APPNAME}"
OutFile "${OUTFILE}"
InstallDir "$PROGRAMFILES64\${APPNAME}"
InstallDirRegKey HKLM "${APPKEY}" "InstallDir"

; Installation pour tous les utilisateurs : un seul emplacement, des
; raccourcis visibles par tous.
RequestExecutionLevel admin

SetCompressor /SOLID lzma
SetCompressorDictSize 64
BrandingText "${APPNAME} — ${COMPANY}"
ShowInstDetails show
ShowUninstDetails show

; ---------- Métadonnées du fichier d'installation ----------
VIProductVersion "${PRODUCTVERSION}.0"
VIAddVersionKey /LANG=1036 "ProductName"      "${APPNAME}"
VIAddVersionKey /LANG=1036 "ProductVersion"   "${PRODUCTVERSION}"
VIAddVersionKey /LANG=1036 "CompanyName"      "${COMPANY}"
VIAddVersionKey /LANG=1036 "FileDescription"  "Installateur de ${APPNAME}"
VIAddVersionKey /LANG=1036 "FileVersion"      "${PRODUCTVERSION}.0"
VIAddVersionKey /LANG=1036 "LegalCopyright"   "${COMPANY}"

; ---------- Interface (Modern UI 2, français) ----------
!include "MUI2.nsh"

!define MUI_ICON   "${ICONFILE}"
!define MUI_UNICON "${ICONFILE}"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APPEXE}"
!define MUI_FINISHPAGE_RUN_TEXT "Lancer ${APPNAME}"
!define MUI_FINISHPAGE_SHOWREADME "$INSTDIR\${README}"
!define MUI_FINISHPAGE_SHOWREADME_TEXT "Afficher le fichier LISEZ-MOI"
!define MUI_FINISHPAGE_SHOWREADME_NOTCHECKED

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "French"

; =============================================================
;  Installation
; =============================================================

; Remplace proprement une version précédente (même version = réinstallation
; par-dessus, sans lancer le désinstalleur).
Section "-Préparation"
  SetRegView 64
  ReadRegStr $R0 HKLM "${UNINSTKEY}" "UninstallString"
  ReadRegStr $R1 HKLM "${UNINSTKEY}" "DisplayVersion"
  StrCmp $R0 "" preparation_terminee
  StrCmp $R1 "${PRODUCTVERSION}" preparation_terminee

  DetailPrint "Suppression de la version précédente ($R1)…"
  ; $R0 contient déjà les guillemets de l'UninstallString. « _?=$INSTDIR »
  ; rend l'exécution synchrone et évite toute course avec la copie
  ; temporaire du désinstalleur.
  ExecWait '$R0 /S _?=$INSTDIR'

preparation_terminee:
SectionEnd

Section "Application ${APPNAME}" SEC_APPLICATION
  SectionIn RO
  SetShellVarContext all
  SetRegView 64
  SetOutPath "$INSTDIR"
  SetOverwrite on

  File "${PUBLISHDIR}/${APPEXE}"
  File "${PUBLISHDIR}/${README}"

  WriteUninstaller "$INSTDIR\Uninstall.exe"

  ; ---------- Raccourcis ----------
  ; Menu Démarrer : visible dans « Toutes les applications » et indexé par
  ; la recherche Windows.
  CreateShortCut "$SMPROGRAMS\${APPNAME}.lnk" \
    "$INSTDIR\${APPEXE}" "" "$INSTDIR\${APPEXE}" 0 SW_SHOWNORMAL "" "${APPDESC}"
  ; Bureau.
  CreateShortCut "$DESKTOP\${APPNAME}.lnk" \
    "$INSTDIR\${APPEXE}" "" "$INSTDIR\${APPEXE}" 0 SW_SHOWNORMAL "" "${APPDESC}"

  ; ---------- Références pour les mises à jour / la désinstallation ----------
  WriteRegStr HKLM "${APPKEY}" "InstallDir" "$INSTDIR"
  WriteRegStr HKLM "${APPKEY}" "Version" "${PRODUCTVERSION}"

  ; « App Paths » : permet de lancer l'application depuis la recherche
  ; Windows ou la boîte Exécuter en tapant son nom d'exécutable.
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\App Paths\${APPEXE}" "" "$INSTDIR\${APPEXE}"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\App Paths\${APPEXE}" "Path" "$INSTDIR"

  WriteRegStr HKLM "${UNINSTKEY}" "DisplayName"     "${APPNAME}"
  WriteRegStr HKLM "${UNINSTKEY}" "DisplayVersion"  "${PRODUCTVERSION}"
  WriteRegStr HKLM "${UNINSTKEY}" "Publisher"       "${COMPANY}"
  WriteRegStr HKLM "${UNINSTKEY}" "DisplayIcon"     "$INSTDIR\${APPEXE}"
  WriteRegStr HKLM "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKLM "${UNINSTKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoRepair" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "EstimatedSize" 108000
SectionEnd

; =============================================================
;  Désinstallation
; =============================================================

Section "Uninstall"
  SetShellVarContext all
  SetRegView 64

  Delete "$DESKTOP\${APPNAME}.lnk"
  Delete "$SMPROGRAMS\${APPNAME}.lnk"

  ; On supprime les fichiers installés, sans toucher aux éventuels
  ; sous-dossiers ajoutés par l'utilisateur.
  Delete "$INSTDIR\${APPEXE}"
  Delete "$INSTDIR\${README}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"

  DeleteRegKey HKLM "${UNINSTKEY}"
  DeleteRegKey HKLM "${APPKEY}"
  DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\App Paths\${APPEXE}"

  ; Les données métier restent dans le profil de l'utilisateur.
  IfSilent donnees_conservees
  MessageBox MB_ICONINFORMATION|MB_OK \
    "SIGMP Offline a été désinstallé.$\r$\n$\r$\nVos données (base sigmp.db, sauvegardes) sont conservées dans :$\r$\n%LOCALAPPDATA%\SIGMPOffline"
donnees_conservees:
SectionEnd
