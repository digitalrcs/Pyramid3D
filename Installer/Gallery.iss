; Use only artwork from this game. Keep the four setup-only resources at
; the start of the solid archive. Setup cleans them from its own temp folder.
#ifndef Artwork
  #error Run Installer/build-installer.ps1 to prepare artwork for Setup.
#endif

[Setup]
WizardStyle=modern dark hidebevels includetitlebar
WizardBackImageFile={#Artwork}\Menu\Obsidian.png
WizardSizePercent=132,136
WizardImageFile={#Artwork}\Textures\TwinDoors.png
WizardSmallImageFile={#Artwork}\Textures\Lotus.png

[Messages]
FinishedHeadingLabel=Pyramid 3D is installed
WizardInstalling=Installing Pyramid 3D
InstallingLabel=Please wait while Setup copies the game and player guide.

[Files]
Source: "{#Artwork}\Menu\Threshold.png"; Flags: dontcopy noencryption nocompression
Source: "{#Artwork}\Textures\Procession.png"; Flags: dontcopy noencryption nocompression
Source: "{#Artwork}\Textures\SolarBarge.png"; Flags: dontcopy noencryption nocompression
Source: "{#Artwork}\Textures\Weighing.png"; Flags: dontcopy noencryption nocompression

[Code]
const
  NoteCount = 4;
var
  Painting: TBitmapImage;
  NoteNumber, NoteTitle, NoteText: TNewStaticText;
  NoteIndex: Integer;
  GalleryReady, UseStone: Boolean;
  LastPercent: Integer;

function HasSetupOption(const Option: String): Boolean;
var
  I: Integer;
begin
  Result := True;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), Option) = 0 then Exit;
  Result := False;
end;

procedure Accent(Caption: TNewStaticText);
begin
  if not UseStone then Exit;
  Caption.StyleElements := [seClient, seBorder];
  Caption.Font.Color := $008ED1FE;
end;

procedure InitializeWizard;
var
  Side, Space: Integer;
begin
  { Keep the native layout and contrast when Windows disables custom styling. }
  UseStone := not HighContrastActive and not HasSetupOption('/NOSTYLE');
  if not UseStone then Exit;
  Side := ScaleY(44);
  with WizardForm do begin
    Space := InnerNotebook.Height;
    OuterNotebook.Height := OuterNotebook.Height - ScaleY(47);
    MainPanel.Top := ScaleY(42);
    PageNameLabel.Left := InnerNotebook.Left + ScaleX(16);
    PageNameLabel.Font.Name := 'Georgia';
    PageNameLabel.Font.Size := PageNameLabel.Font.Size * 3 div 2;
    PageNameLabel.Height := ScaleY(24);
    Accent(PageNameLabel);
    PageDescriptionLabel.Top := PageNameLabel.Top + PageNameLabel.Height + ScaleY(2);
    PageDescriptionLabel.Left := PageNameLabel.Left;
    PageDescriptionLabel.Width := MainPanel.ClientWidth - ScaleX(142) - Side;
    PageNameLabel.Width := PageDescriptionLabel.Width;
    WizardSmallBitmapImage.SetBounds(MainPanel.ClientWidth - ScaleX(64) - Side, ScaleY(10), Side, Side);
    InnerNotebook.SetBounds(InnerNotebook.Left + ScaleX(16), InnerNotebook.Top + ScaleY(44),
      InnerNotebook.Width - ScaleX(32), Space - ScaleY(90));
    BackButton.Left := BackButton.Left - ScaleX(50);
    NextButton.Left := NextButton.Left - ScaleX(50);
    CancelButton.Left := CancelButton.Left - ScaleX(50);
    BackButton.Top := BackButton.Top - ScaleY(47);
    NextButton.Top := NextButton.Top - ScaleY(47);
    CancelButton.Top := CancelButton.Top - ScaleY(47);
  end;
end;

procedure FinishLayout;
var
  H, X, W, Y: Integer;
begin
  if not UseStone then Exit;
  with WizardForm do begin
    H := FinishedPage.ClientHeight - ScaleY(92);
    WizardBitmapImage2.SetBounds(ScaleX(60), ScaleY(60), H * 2 div 3, H);
    X := WizardBitmapImage2.Left + WizardBitmapImage2.Width + ScaleX(24);
    W := FinishedPage.ClientWidth - X - ScaleX(61);
    FinishedHeadingLabel.SetBounds(X, ScaleY(95), W, FinishedHeadingLabel.Height);
    FinishedHeadingLabel.Font.Name := 'Georgia';
    FinishedHeadingLabel.Font.Size := PageNameLabel.Font.Size;
    Accent(FinishedHeadingLabel);
    FinishedHeadingLabel.AdjustHeight;
    Y := FinishedHeadingLabel.Top + FinishedHeadingLabel.Height + ScaleY(17);
    FinishedLabel.SetBounds(X, Y, W, FinishedLabel.Height);
    FinishedLabel.AdjustHeight;
    Y := FinishedLabel.Top + FinishedLabel.Height + ScaleY(17);
    RunList.SetBounds(X, Y, W, FinishedPage.ClientHeight - Y - ScaleY(10));
    YesRadio.SetBounds(X, Y, W, YesRadio.Height);
    NoRadio.SetBounds(X, Y + YesRadio.Height + ScaleY(5), W, NoRadio.Height);
  end;
end;

function GalleryLabel: TNewStaticText;
begin
  Result := TNewStaticText.Create(WizardForm);
  Result.Parent := WizardForm.InstallingPage;
  Result.AutoSize := False;
  Result.WordWrap := True;
  Result.ShowAccelChar := False;
end;

procedure ShowNote(Index: Integer);
var
  FileName, Title, Hint: String;
  X, Y, W, H, ArtW, ArtH, TextX, TextW, LinesH, CaptionY: Integer;
begin
  if not GalleryReady or (Index = NoteIndex) then Exit;
  case Index of
    0: begin
      FileName := 'Threshold.png';
      Title := 'At sundown';
      Hint := 'Pick up the lamp in the first room. Light it before you enter the passage.';
    end;
    1: begin
      FileName := 'Procession.png';
      Title := 'Three relics';
      Hint := 'On each floor, bring three relics to the altar in the first room.';
    end;
    2: begin
      FileName := 'SolarBarge.png';
      Title := 'Your trail';
      Hint := 'Open your map to retrace your steps. It marks each room you have visited.';
    end;
    3: begin
      FileName := 'Weighing.png';
      Title := 'The scribe';
      Hint := 'Read the scribe''s tablet. Your journal keeps the riddle handy at the gate.';
    end;
  else
    Exit;
  end;
  try
    X := WizardForm.ProgressGauge.Left;
    Y := WizardForm.ProgressGauge.Top + WizardForm.ProgressGauge.Height + ScaleY(16);
    W := WizardForm.ProgressGauge.Width;
    H := WizardForm.InstallingPage.ClientHeight - Y - ScaleY(4);
    if (W < ScaleX(375)) or (H < ScaleY(108)) then Exit;
    Painting.PngImage.LoadFromFile(ExpandConstant('{tmp}\') + FileName);
    ArtW := W * 62 div 100;
    TextX := X + ArtW + ScaleX(20);
    TextW := X + W - TextX;
    ArtH := ArtW * Painting.PngImage.Height div Painting.PngImage.Width;
    if ArtH > H then begin
      ArtH := H;
      ArtW := H * Painting.PngImage.Width div Painting.PngImage.Height;
    end;
    Painting.SetBounds(X + (TextX - X - ScaleX(20) - ArtW) div 2, Y + (H - ArtH) div 2, ArtW, ArtH);
    NoteNumber.Width := TextW;
    NoteNumber.Caption := Format('FIELD NOTES    %d / %d', [Index + 1, NoteCount]);
    NoteNumber.AdjustHeight;
    NoteTitle.Width := TextW;
    NoteTitle.Caption := Title;
    NoteTitle.AdjustHeight;
    NoteText.Width := TextW;
    NoteText.Caption := Hint;
    NoteText.AdjustHeight;
    LinesH := NoteNumber.Height + NoteTitle.Height + NoteText.Height + ScaleY(16);
    CaptionY := Y + (H - LinesH) div 2;
    NoteNumber.Left := TextX;
    NoteNumber.Top := CaptionY;
    NoteTitle.Left := TextX;
    NoteTitle.Top := CaptionY + NoteNumber.Height + ScaleY(5);
    NoteText.Left := TextX;
    NoteText.Top := NoteTitle.Top + NoteTitle.Height + ScaleY(11);
    NoteNumber.Visible := LinesH <= H;
    NoteTitle.Visible := NoteNumber.Visible;
    NoteText.Visible := NoteNumber.Visible;
    Painting.Visible := True;
    NoteIndex := Index;
    Log(Format('Pyramid gallery %d of %d (%s)', [Index + 1, NoteCount, FileName]));
  except
    GalleryReady := False;
    Painting.Visible := False;
    NoteNumber.Visible := False;
    NoteTitle.Visible := False;
    NoteText.Visible := False;
    Log('Skipping gallery. ' + GetExceptionMessage);
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpFinished then FinishLayout;
  if (CurPageID <> wpInstalling) or GalleryReady then Exit;
  if HasSetupOption('/VERYSILENT') then Exit;
  LastPercent := -1;
  try
    ExtractTemporaryFile('Threshold.png');
    ExtractTemporaryFile('Procession.png');
    ExtractTemporaryFile('SolarBarge.png');
    ExtractTemporaryFile('Weighing.png');
    Painting := TBitmapImage.Create(WizardForm);
    Painting.Parent := WizardForm.InstallingPage;
    Painting.Stretch := True;
    NoteNumber := GalleryLabel;
    NoteNumber.Font.Style := [fsBold];
    Accent(NoteNumber);
    NoteTitle := GalleryLabel;
    NoteTitle.Font.Name := 'Georgia';
    NoteTitle.Font.Size := NoteTitle.Font.Size * 3 div 2;
    NoteTitle.Font.Style := [fsBold];
    NoteText := GalleryLabel;
    NoteText.Font.Size := NoteText.Font.Size + 1;
    NoteIndex := -1;
    GalleryReady := True;
    ShowNote(0);
  except
    Log('Gallery unavailable. ' + GetExceptionMessage);
  end;
end;

procedure CurInstallProgressChanged(CurProgress, MaxProgress: Integer);
var
  Percent: Integer;
begin
  if not GalleryReady or (MaxProgress <= 0) or (CurProgress < 0) or (CurProgress > MaxProgress) then Exit;
  Percent := (Int64(CurProgress) * 100) div MaxProgress;
  if Percent <= LastPercent then Exit;
  LastPercent := Percent;
  WizardForm.PageNameLabel.Caption := SetupMessage(msgWizardInstalling) + '     ' + IntToStr(Percent) + '%';
  if Percent = 100 then ShowNote(NoteCount - 1)
  else ShowNote((Percent * NoteCount) div 100);
end;
