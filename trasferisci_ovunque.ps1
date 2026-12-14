# ==============================================================================
#  TRASFERISCI OVUNQUE - finestra
#  Grafica di "trasferisci-server-wifi"; il lavoro sui file sta tutto in motore.ps1
# ==============================================================================
$ErrorActionPreference = 'Stop'


$script:BrowserXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Scegli la cartella"
        Width="680" Height="550" MinWidth="560" MinHeight="440"
        WindowStartupLocation="CenterOwner"
        Background="#0F172A" Foreground="#E2E8F0" FontFamily="Segoe UI">
    <Window.Resources>
        <Style TargetType="Button">
            <Setter Property="Background" Value="#1E293B"/>
            <Setter Property="Foreground" Value="#F8FAFC"/>
            <Setter Property="BorderBrush" Value="#334155"/>
            <Setter Property="BorderThickness" Value="1"/>
            <Setter Property="Padding" Value="12,6"/>
            <Setter Property="FontWeight" Value="SemiBold"/>
            <Setter Property="Cursor" Value="Hand"/>
            <Setter Property="Template">
                <Setter.Value>
                    <ControlTemplate TargetType="Button">
                        <Border x:Name="bd" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
                                BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="6" Padding="{TemplateBinding Padding}">
                            <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
                        </Border>
                        <ControlTemplate.Triggers>
                            <Trigger Property="IsMouseOver" Value="True">
                                <Setter TargetName="bd" Property="Opacity" Value="0.88"/>
                            </Trigger>
                            <Trigger Property="IsEnabled" Value="False">
                                <Setter TargetName="bd" Property="Opacity" Value="0.45"/>
                            </Trigger>
                        </ControlTemplate.Triggers>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
        </Style>
    </Window.Resources>
    <Grid Margin="14">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="*"/>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="Auto"/>
        </Grid.RowDefinitions>

        <Border Grid.Row="0" Background="#1E293B" BorderBrush="#334155" BorderThickness="1" CornerRadius="8" Padding="10" Margin="0,0,0,8">
            <Grid>
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="*"/>
                    <ColumnDefinition Width="Auto"/>
                </Grid.ColumnDefinitions>
                <StackPanel Grid.Column="0">
                    <TextBlock Text="Cartella (puoi anche scriverla e premere INVIO, per esempio \\server\cartella):" FontSize="11" Foreground="#94A3B8"/>
                    <TextBox x:Name="TxtCurrentPath" FontSize="14" FontWeight="Bold" Foreground="#38BDF8" Background="#0F172A" BorderBrush="#334155" CaretBrush="#38BDF8" Padding="6,4" Margin="0,4,0,0"/>
                </StackPanel>
                <TextBlock x:Name="TxtFreeSpace" Grid.Column="1" Text="Liberi: --" VerticalAlignment="Center" Foreground="#22C55E" FontWeight="SemiBold" Margin="10,0,0,0"/>
            </Grid>
        </Border>

        <WrapPanel x:Name="PanelDrives" Grid.Row="1" Margin="0,0,0,2"/>

        <StackPanel Grid.Row="2" Orientation="Horizontal" Margin="0,0,0,8">
            <Button x:Name="BtnUp" Content="⬆ Cartella superiore" Margin="0,0,8,0"/>
            <Button x:Name="BtnNewFolder" Content="＋ Nuova cartella" Background="#0369A1" BorderBrush="#0284C7" Margin="0,0,8,0"/>
            <Button x:Name="BtnRefresh" Content="↻ Aggiorna"/>
        </StackPanel>

        <Border Grid.Row="3" Background="#1E293B" BorderBrush="#334155" BorderThickness="1" CornerRadius="8" Padding="4">
            <ListBox x:Name="LstFolders" Background="Transparent" BorderThickness="0" Foreground="#F8FAFC" FontSize="13">
                <ListBox.ItemContainerStyle>
                    <Style TargetType="ListBoxItem">
                        <Setter Property="Padding" Value="8,6"/>
                        <Setter Property="Margin" Value="0,1"/>
                        <Setter Property="Cursor" Value="Hand"/>
                    </Style>
                </ListBox.ItemContainerStyle>
            </ListBox>
        </Border>

        <Border x:Name="PanelNewFolder" Grid.Row="4" Visibility="Collapsed" Background="#1E293B" BorderBrush="#38BDF8" BorderThickness="1" CornerRadius="8" Padding="10" Margin="0,10,0,0">
            <Grid>
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="Auto"/>
                    <ColumnDefinition Width="*"/>
                    <ColumnDefinition Width="Auto"/>
                    <ColumnDefinition Width="Auto"/>
                </Grid.ColumnDefinitions>
                <TextBlock Grid.Column="0" Text="Nome cartella:" VerticalAlignment="Center" Margin="0,0,8,0"/>
                <TextBox x:Name="TxtNewFolderName" Grid.Column="1" Background="#0F172A" Foreground="#F8FAFC" BorderBrush="#475569" Padding="6,4" VerticalContentAlignment="Center"/>
                <Button x:Name="BtnCreateConfirm" Grid.Column="2" Content="Crea" Background="#16A34A" BorderBrush="#22C55E" Margin="8,0,6,0"/>
                <Button x:Name="BtnCreateCancel" Grid.Column="3" Content="Annulla"/>
            </Grid>
        </Border>

        <Grid Grid.Row="5" Margin="0,12,0,0">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*"/>
                <ColumnDefinition Width="Auto"/>
                <ColumnDefinition Width="Auto"/>
            </Grid.ColumnDefinitions>
            <TextBlock Grid.Column="0" Text="Doppio click su una cartella per aprirla." VerticalAlignment="Center" Foreground="#94A3B8" FontSize="12"/>
            <Button x:Name="BtnUseFolder" Grid.Column="1" Content="✔ Usa questa cartella" Background="#16A34A" BorderBrush="#22C55E" Margin="0,0,8,0" Padding="16,8"/>
            <Button x:Name="BtnCancel" IsCancel="True" Grid.Column="2" Content="Annulla" Padding="14,8"/>
        </Grid>
    </Grid>
</Window>
"@

$script:ReadmeXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Guida rapida — Trasferisci Ovunque"
        Width="720" Height="620" MinWidth="600" MinHeight="480"
        WindowStartupLocation="CenterOwner"
        Background="#0F172A" Foreground="#E2E8F0" FontFamily="Segoe UI">
    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="*"/>
            <RowDefinition Height="Auto"/>
        </Grid.RowDefinitions>
        <TextBlock Grid.Row="0" Text="📖 Guida rapida al funzionamento" FontSize="18" FontWeight="Bold" Foreground="#38BDF8" Margin="0,0,0,10"/>
        <ScrollViewer Grid.Row="1" VerticalScrollBarVisibility="Auto" Padding="0,0,6,0">
            <StackPanel>
                <Border Background="#1E293B" BorderBrush="#334155" BorderThickness="1" CornerRadius="8" Padding="12" Margin="0,0,0,10">
                    <StackPanel>
                        <TextBlock Text="1. Come si usa in 3 passi" FontWeight="Bold" FontSize="14" Foreground="#4ADE80" Margin="0,0,0,4"/>
                        <TextBlock TextWrapping="Wrap" Foreground="#E2E8F0" FontSize="12.5" Text="• ORIGINE: trascina nella finestra file o cartelle, anche insieme (oppure usa Cartella / File).&#10;• DESTINAZIONE: clicca un disco in alto, un preferito, oppure Scegli cartella. Va bene tutto: dischi interni, USB, dischi di rete, \\server\cartella.&#10;• AVVIO: lascia COPIA o scegli SPOSTA, poi premi Avvia subito. Prima di partire vedi sempre un riepilogo: finché non confermi non succede niente."/>
                    </StackPanel>
                </Border>

                <Border Background="#1E293B" BorderBrush="#334155" BorderThickness="1" CornerRadius="8" Padding="12" Margin="0,0,0,10">
                    <StackPanel>
                        <TextBlock Text="2. Copia o sposta?" FontWeight="Bold" FontSize="14" Foreground="#38BDF8" Margin="0,0,0,4"/>
                        <TextBlock TextWrapping="Wrap" Foreground="#E2E8F0" FontSize="12.5" Text="• COPIA: gli originali restano dove sono. È la scelta normale.&#10;• SPOSTA: copia tutto, poi rilegge e confronta ogni file, e solo se è tutto uguale toglie gli originali. Se anche un solo file ha problemi, non toglie niente. Gli originali tolti non passano dal Cestino.&#10;• Ricontrolla ogni file: si accende da solo con SPOSTA. Puoi usarlo anche con COPIA: ci mette circa il doppio, ma sei sicuro al cento per cento."/>
                    </StackPanel>
                </Border>

                <Border Background="#1E293B" BorderBrush="#334155" BorderThickness="1" CornerRadius="8" Padding="12" Margin="0,0,0,10">
                    <StackPanel>
                        <TextBlock Text="3. Velocità" FontWeight="Bold" FontSize="14" Foreground="#FBBF24" Margin="0,0,0,4"/>
                        <TextBlock TextWrapping="Wrap" Foreground="#E2E8F0" FontSize="12.5" Text="• Normale: un file alla volta, la migliore per video e file grandi.&#10;• Veloce: 8 file insieme, utile con migliaia di file piccoli (foto, fumetti, musica).&#10;• Disco danneggiato: per salvare i file da un disco rovinato. Salta quelli illeggibili, se li ricorda e alla fine ti lascia l'elenco da recuperare. Solo COPIA.&#10;• Delicata: rallenta apposta, per non disturbare chi sta usando quel disco o la rete."/>
                    </StackPanel>
                </Border>

                <Border Background="#1E293B" BorderBrush="#334155" BorderThickness="1" CornerRadius="8" Padding="12">
                    <StackPanel>
                        <TextBlock Text="4. Se qualcosa va storto" FontWeight="Bold" FontSize="14" Foreground="#C084FC" Margin="0,0,0,4"/>
                        <TextBlock TextWrapping="Wrap" Foreground="#E2E8F0" FontSize="12.5" Text="• Interrotto, PC spento o disco scollegato: riapri il programma e premi AVVIA CODA. Riprende e rifà solo i file rimasti a metà.&#10;• File già presenti: se sono uguali li salta. Se sono diversi ti chiede cosa fare; se non scegli niente, restano quelli che ci sono già.&#10;• Escludi: scrivi i nomi da non trasferire, per esempio *.tmp; node_modules. Con SPOSTA restano nell'origine.&#10;• Simula: mostra il riepilogo senza copiare niente.&#10;• Apri cartella Log: i file resoconto dicono in italiano cosa è stato fatto.&#10;• Password di rete: se un server la chiede, usa Collega in alto a destra. La chiede Windows, questo programma non la vede."/>
                    </StackPanel>
                </Border>
            </StackPanel>
        </ScrollViewer>
        <Button x:Name="BtnCloseReadme" Grid.Row="2" Content="Chiudi guida" HorizontalAlignment="Right" Margin="0,12,0,0" Padding="16,7" Background="#0284C7" Foreground="#FFFFFF" BorderBrush="#38BDF8"/>
    </Grid>
</Window>
"@

$script:CountdownXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Azione automatica al termine"
        Width="440" Height="210" ResizeMode="NoResize"
        WindowStartupLocation="CenterOwner" Topmost="True"
        Background="#0F172A" Foreground="#F8FAFC" FontFamily="Segoe UI">
    <Window.Resources>
        <Style TargetType="Button">
            <Setter Property="Background" Value="#1E293B"/>
            <Setter Property="Foreground" Value="#F8FAFC"/>
            <Setter Property="BorderBrush" Value="#475569"/>
            <Setter Property="BorderThickness" Value="1"/>
            <Setter Property="Padding" Value="14,7"/>
            <Setter Property="FontWeight" Value="SemiBold"/>
            <Setter Property="Cursor" Value="Hand"/>
            <Setter Property="Template">
                <Setter.Value>
                    <ControlTemplate TargetType="Button">
                        <Border x:Name="bd" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
                                BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="6" Padding="{TemplateBinding Padding}">
                            <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
                        </Border>
                        <ControlTemplate.Triggers>
                            <Trigger Property="IsMouseOver" Value="True">
                                <Setter TargetName="bd" Property="Opacity" Value="0.86"/>
                            </Trigger>
                        </ControlTemplate.Triggers>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
        </Style>
    </Window.Resources>
    <Grid Margin="18">
        <Grid.RowDefinitions>
            <RowDefinition Height="*"/>
            <RowDefinition Height="Auto"/>
        </Grid.RowDefinitions>
        <StackPanel Grid.Row="0" VerticalAlignment="Center">
            <TextBlock x:Name="TxtActionTitle" Text="Trasferimento completato!" FontSize="17" FontWeight="Bold" Foreground="#22C55E"/>
            <TextBlock x:Name="TxtActionSub" Text="Il PC verrà spento tra 60 secondi..." FontSize="14" Foreground="#E2E8F0" Margin="0,8,0,0" TextWrapping="Wrap"/>
        </StackPanel>
        <StackPanel Grid.Row="1" Orientation="Horizontal" HorizontalAlignment="Right">
            <Button x:Name="BtnExecNow" Content="Esegui subito" Background="#B45309" BorderBrush="#F59E0B" Margin="0,0,10,0"/>
            <Button x:Name="BtnCancelAction" IsCancel="True" Content="Annulla" Background="#1E293B" BorderBrush="#38BDF8"/>
        </StackPanel>
    </Grid>
</Window>
"@

$script:InputXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Width="380" Height="165" ResizeMode="NoResize"
        WindowStartupLocation="CenterOwner" Background="#0F172A" Foreground="#F8FAFC" FontFamily="Segoe UI">
    <Grid Margin="14">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="*"/>
        </Grid.RowDefinitions>
        <TextBlock Grid.Row="0" x:Name="TxtPrompt" Foreground="#E2E8F0" Margin="0,0,0,8"/>
        <TextBox x:Name="TxtVal" Grid.Row="1" Background="#1E293B" Foreground="#F8FAFC" BorderBrush="#38BDF8" Padding="6,5"/>
        <StackPanel Grid.Row="2" Orientation="Horizontal" HorizontalAlignment="Right" VerticalAlignment="Bottom">
            <Button x:Name="BtnOk" Content="Salva" Width="80" Margin="0,0,8,0" IsDefault="True" Background="#16A34A" Foreground="#FFFFFF" Padding="8,5"/>
            <Button x:Name="BtnNo" Content="Annulla" Width="80" IsCancel="True" Background="#1E293B" Foreground="#F8FAFC" Padding="8,5"/>
        </StackPanel>
    </Grid>
</Window>
"@

$script:CardXaml = @"
<Border xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Background="#1E293B" BorderBrush="#334155" BorderThickness="1" CornerRadius="8" Padding="10,7" Margin="0,0,8,6" Cursor="Hand">
    <StackPanel>
        <Grid>
            <Grid.ColumnDefinitions><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
            <TextBlock x:Name="Nome" Grid.Column="0" FontWeight="Bold" FontSize="13" Foreground="#F8FAFC" TextTrimming="CharacterEllipsis" Margin="0,0,6,0"/>
            <TextBlock x:Name="Liberi" Grid.Column="1" FontSize="12" FontWeight="SemiBold" Foreground="#38BDF8"/>
        </Grid>
        <Border Background="#0F172A" CornerRadius="4" Height="8" Margin="0,5,0,3" ClipToBounds="True">
            <ProgressBar x:Name="Barra" Minimum="0" Maximum="100" Background="Transparent" BorderThickness="0" Foreground="#22C55E"/>
        </Border>
        <TextBlock x:Name="Sotto" FontSize="11" Foreground="#94A3B8"/>
    </StackPanel>
</Border>
"@

$script:RiepilogoXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Riepilogo prima di partire" Width="820" SizeToContent="Height" MaxHeight="800" MinWidth="620"
        WindowStartupLocation="CenterOwner" Background="#0F172A" Foreground="#E2E8F0" FontFamily="Segoe UI">
    <Window.Resources>
        <Style TargetType="Button">
            <Setter Property="Background" Value="#1E293B"/>
            <Setter Property="Foreground" Value="#F8FAFC"/>
            <Setter Property="BorderBrush" Value="#475569"/>
            <Setter Property="BorderThickness" Value="1"/>
            <Setter Property="Padding" Value="11,6"/>
            <Setter Property="FontWeight" Value="SemiBold"/>
            <Setter Property="Cursor" Value="Hand"/>
            <Setter Property="Template">
                <Setter.Value>
                    <ControlTemplate TargetType="Button">
                        <Border x:Name="bd" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
                                BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="6" Padding="{TemplateBinding Padding}">
                            <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
                        </Border>
                        <ControlTemplate.Triggers>
                            <Trigger Property="IsMouseOver" Value="True">
                                <Setter TargetName="bd" Property="Opacity" Value="0.86"/>
                            </Trigger>
                            <Trigger Property="IsEnabled" Value="False">
                                <Setter TargetName="bd" Property="Opacity" Value="0.40"/>
                            </Trigger>
                        </ControlTemplate.Triggers>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
        </Style>
    </Window.Resources>
    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="*"/>
            <RowDefinition Height="Auto"/>
        </Grid.RowDefinitions>
        <TextBlock x:Name="TxtTitolo" FontSize="19" FontWeight="Bold" Foreground="#F8FAFC" Margin="0,0,0,10"/>
        <ScrollViewer Grid.Row="1" VerticalScrollBarVisibility="Auto">
            <StackPanel>
                <StackPanel x:Name="PanelLavori"/>
                <TextBlock Text="SPAZIO" FontWeight="Bold" FontSize="12" Foreground="#94A3B8" Margin="0,4,0,4"/>
                <StackPanel x:Name="PanelSpazio" Margin="0,0,0,10"/>
                <Border x:Name="PanelDiversi" Visibility="Collapsed" Background="#451A03" BorderBrush="#F59E0B" BorderThickness="1" CornerRadius="8" Padding="10" Margin="0,0,0,10">
                    <StackPanel>
                        <TextBlock x:Name="TxtDiversi" Foreground="#FDE68A" FontWeight="SemiBold" FontSize="13" TextWrapping="Wrap" Margin="0,0,0,6"/>
                        <RadioButton x:Name="RbLascia" IsChecked="True" GroupName="Div" Foreground="#F8FAFC" Margin="0,0,0,4" Content="Lascia quelli che ci sono già (consigliato): questi file non vengono copiati"/>
                        <RadioButton x:Name="RbSostituisci" GroupName="Div" Foreground="#FCA5A5" Margin="0,0,0,8" Content="Sostituiscili con quelli dell'origine: quelli di là andranno persi"/>
                        <TextBox x:Name="TxtElencoDiversi" IsReadOnly="True" MaxHeight="110" VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Auto" Background="#0F172A" Foreground="#CBD5E1" BorderBrush="#78350F" FontSize="11" Padding="6,4"/>
                    </StackPanel>
                </Border>
                <CheckBox x:Name="ChkRiprova" Visibility="Collapsed" Foreground="#FDE68A" FontSize="13" Margin="0,0,0,10"/>
                <Border x:Name="BoxAvvisi" Visibility="Collapsed" Background="#1E293B" BorderBrush="#475569" BorderThickness="1" CornerRadius="8" Padding="10">
                    <TextBlock x:Name="TxtAvvisi" Foreground="#E2E8F0" FontSize="12.5" TextWrapping="Wrap"/>
                </Border>
            </StackPanel>
        </ScrollViewer>
        <StackPanel Grid.Row="2" Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,14,0,0">
            <Button x:Name="BtnNo" Content="Annulla" IsCancel="True" Padding="16,8" Margin="0,0,10,0"/>
            <Button x:Name="BtnVia" Content="▶ Parti" Background="#16A34A" BorderBrush="#22C55E" Padding="20,8"/>
        </StackPanel>
    </Grid>
</Window>
"@

$script:MainWindowXaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Trasferisci Ovunque"
        Width="1120" Height="850" MinWidth="980" MinHeight="740"
        WindowStartupLocation="CenterScreen" AllowDrop="True"
        Background="#0F172A" Foreground="#E2E8F0" FontFamily="Segoe UI">
    <Window.Resources>
        <Style TargetType="Button">
            <Setter Property="Background" Value="#1E293B"/>
            <Setter Property="Foreground" Value="#F8FAFC"/>
            <Setter Property="BorderBrush" Value="#475569"/>
            <Setter Property="BorderThickness" Value="1"/>
            <Setter Property="Padding" Value="11,6"/>
            <Setter Property="FontWeight" Value="SemiBold"/>
            <Setter Property="Cursor" Value="Hand"/>
            <Setter Property="Template">
                <Setter.Value>
                    <ControlTemplate TargetType="Button">
                        <Border x:Name="bd" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
                                BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="6" Padding="{TemplateBinding Padding}">
                            <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
                        </Border>
                        <ControlTemplate.Triggers>
                            <Trigger Property="IsMouseOver" Value="True">
                                <Setter TargetName="bd" Property="Opacity" Value="0.86"/>
                            </Trigger>
                            <Trigger Property="IsEnabled" Value="False">
                                <Setter TargetName="bd" Property="Opacity" Value="0.40"/>
                            </Trigger>
                        </ControlTemplate.Triggers>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
        </Style>
        <Style TargetType="TextBox">
            <Setter Property="Background" Value="#0F172A"/>
            <Setter Property="Foreground" Value="#F8FAFC"/>
            <Setter Property="BorderBrush" Value="#334155"/>
            <Setter Property="BorderThickness" Value="1"/>
            <Setter Property="Padding" Value="8,5"/>
            <Setter Property="VerticalContentAlignment" Value="Center"/>
            <Setter Property="CaretBrush" Value="#38BDF8"/>
        </Style>
        <Style TargetType="RadioButton">
            <Setter Property="Foreground" Value="#E2E8F0"/>
            <Setter Property="VerticalContentAlignment" Value="Center"/>
            <Setter Property="Cursor" Value="Hand"/>
        </Style>
        <Style TargetType="CheckBox">
            <Setter Property="Foreground" Value="#E2E8F0"/>
            <Setter Property="VerticalContentAlignment" Value="Center"/>
            <Setter Property="Cursor" Value="Hand"/>
        </Style>
        <Style TargetType="GridViewColumnHeader">
            <Setter Property="Background" Value="#0F172A"/>
            <Setter Property="Foreground" Value="#94A3B8"/>
            <Setter Property="BorderBrush" Value="#334155"/>
            <Setter Property="BorderThickness" Value="0,0,1,1"/>
            <Setter Property="Padding" Value="8,6"/>
            <Setter Property="HorizontalContentAlignment" Value="Left"/>
            <Setter Property="FontWeight" Value="SemiBold"/>
        </Style>
        <Style TargetType="ListViewItem">
            <Setter Property="Foreground" Value="#E2E8F0"/>
            <Setter Property="Background" Value="Transparent"/>
            <Setter Property="Padding" Value="4,5"/>
            <Setter Property="BorderThickness" Value="0,0,0,1"/>
            <Setter Property="BorderBrush" Value="#1E293B"/>
            <Style.Triggers>
                <Trigger Property="IsMouseOver" Value="True">
                    <Setter Property="Background" Value="#1E293B"/>
                </Trigger>
                <Trigger Property="IsSelected" Value="True">
                    <Setter Property="Background" Value="#0369A1"/>
                    <Setter Property="Foreground" Value="#FFFFFF"/>
                </Trigger>
            </Style.Triggers>
        </Style>
    </Window.Resources>

    <Grid Margin="14">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="*"/>
            <RowDefinition Height="Auto"/>
        </Grid.RowDefinitions>

        <!-- FASCIA 1: HEADER + SERVER DI RETE -->
        <Border Grid.Row="0" Background="#1E293B" BorderBrush="#334155" BorderThickness="1" CornerRadius="10" Padding="14,10" Margin="0,0,0,10">
            <Grid>
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="*"/>
                    <ColumnDefinition Width="Auto"/>
                </Grid.ColumnDefinitions>
                <StackPanel Grid.Column="0">
                    <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
                        <TextBlock Text="Trasferisci Ovunque" FontSize="19" FontWeight="Bold" Foreground="#F8FAFC"/>
                        <Border x:Name="BadgeConn" Background="#064E3B" CornerRadius="10" Padding="9,3" Margin="12,0,0,0" VerticalAlignment="Center">
                            <TextBlock x:Name="TxtConnStatus" Text="● Controllo..." FontSize="12" FontWeight="SemiBold" Foreground="#34D399"/>
                        </Border>
                        <Button x:Name="BtnReadme" Content="❓ Guida" Margin="8,0,0,0" Padding="9,3" FontSize="12" Background="#334155" BorderBrush="#475569" ToolTip="Apri la guida rapida al funzionamento dell'app"/>
                    </StackPanel>
                    <TextBlock Text="Trascina qui dentro file o cartelle (anche più insieme), scegli dove metterli e avvia." FontSize="12" Foreground="#94A3B8" Margin="0,3,0,0"/>
                </StackPanel>

                <Border Grid.Column="1" Background="#0F172A" BorderBrush="#334155" BorderThickness="1" CornerRadius="8" Padding="10,6" VerticalAlignment="Center">
                    <StackPanel>
                        <TextBlock Text="Server di rete (se chiede la password):" FontSize="11" Foreground="#94A3B8" Margin="0,0,0,4"/>
                        <StackPanel Orientation="Horizontal">
                            <TextBox x:Name="TxtServer" Width="170" Padding="6,3" Margin="0,0,6,0" ToolTip="Nome o indirizzo del computer di rete, per esempio 192.168.1.50 oppure NAS"/>
                            <Button x:Name="BtnServer" Content="🔑 Collega" Padding="9,3" Background="#0F4C81" BorderBrush="#0284C7" ToolTip="Apre il server in Esplora file: se serve una password la chiede Windows"/>
                        </StackPanel>
                    </StackPanel>
                </Border>
            </Grid>
        </Border>

        <!-- FASCIA 2: TUTTI I DISCHI COLLEGATI -->
        <Grid Grid.Row="1" Margin="0,0,0,4">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*"/>
                <ColumnDefinition Width="Auto"/>
            </Grid.ColumnDefinitions>
            <ScrollViewer Grid.Column="0" VerticalScrollBarVisibility="Auto" MaxHeight="152">
                <UniformGrid x:Name="PanelDischi" Columns="5" VerticalAlignment="Top"/>
            </ScrollViewer>
            <Button x:Name="BtnRefreshDisks" Grid.Column="1" Content="↻ Aggiorna" Padding="10,5" VerticalAlignment="Top" ToolTip="Cerca di nuovo i dischi collegati"/>
        </Grid>

        <!-- FASCIA 3: CONFIGURA ELEMENTO -->
        <Border x:Name="BorderSourcePanel" Grid.Row="2" Background="#1E293B" BorderBrush="#334155" BorderThickness="1" CornerRadius="10" Padding="12" Margin="0,0,0,10">
            <Grid>
                <Grid.RowDefinitions>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="Auto"/>
                </Grid.RowDefinitions>

                <!-- ORIGINE -->
                <Grid Grid.Row="0" Margin="0,0,0,8">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="95"/>
                        <ColumnDefinition Width="*"/>
                        <ColumnDefinition Width="Auto"/>
                    </Grid.ColumnDefinitions>
                    <StackPanel Grid.Column="0" VerticalAlignment="Center">
                        <TextBlock Text="ORIGINE:" FontWeight="Bold" FontSize="12" Foreground="#94A3B8"/>
                        <TextBlock x:Name="TxtSourceSummary" Text="Nessuna" FontSize="11" Foreground="#38BDF8"/>
                    </StackPanel>
                    <TextBox x:Name="TxtSource" Grid.Column="1" AllowDrop="True" Margin="0,0,8,0" ToolTip="Trascina qui file o cartelle, oppure incolla un percorso"/>
                    <StackPanel Grid.Column="2" Orientation="Horizontal">
                        <Button x:Name="BtnPickSrcFolder" Content="📁 Cartella" Margin="0,0,6,0"/>
                        <Button x:Name="BtnPickSrcFiles" Content="📄 File"/>
                    </StackPanel>
                </Grid>

                <!-- DESTINAZIONE -->
                <Grid Grid.Row="1" Margin="0,0,0,6">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="95"/>
                        <ColumnDefinition Width="*"/>
                        <ColumnDefinition Width="Auto"/>
                    </Grid.ColumnDefinitions>
                    <StackPanel Grid.Column="0" VerticalAlignment="Center">
                        <TextBlock Text="DESTINAZIONE:" FontWeight="Bold" FontSize="12" Foreground="#94A3B8"/>
                        <TextBlock x:Name="TxtDestSpace" Text="Liberi: --" FontSize="11" Foreground="#22C55E"/>
                    </StackPanel>
                    <StackPanel Grid.Column="1" Margin="0,0,8,0">
                        <TextBox x:Name="TxtDest" ToolTip="Scegli un disco in alto, un preferito qui sotto, oppure incolla il percorso"/>
                        <StackPanel Orientation="Horizontal" Margin="2,4,0,0">
                            <CheckBox x:Name="ChkCreateSubfolder" Content="Crea la sottocartella con il nome dell'origine" IsChecked="True" FontSize="11" Margin="0,0,18,0" Foreground="#CBD5E1"/>
                            <CheckBox x:Name="ChkCompleto" Content="Ricontrolla ogni file dopo la copia (più lento, più sicuro)" FontSize="11" Foreground="#CBD5E1" ToolTip="Rilegge originale e copia e li confronta per intero. Con SPOSTA si accende da solo."/>
                        </StackPanel>
                        <Grid Margin="2,6,0,0">
                            <Grid.ColumnDefinitions>
                                <ColumnDefinition Width="Auto"/>
                                <ColumnDefinition Width="280"/>
                                <ColumnDefinition Width="*"/>
                            </Grid.ColumnDefinitions>
                            <TextBlock Text="Escludi:" FontSize="11" Foreground="#CBD5E1" VerticalAlignment="Center" Margin="0,0,8,0"/>
                            <TextBox x:Name="TxtEscludi" Grid.Column="1" FontSize="11" Padding="6,3" ToolTip="Nomi di file o cartelle da NON trasferire, separati da punto e virgola. * vale per qualsiasi testo. Vale per le cartelle, non per i file scelti uno a uno."/>
                            <TextBlock Grid.Column="2" Text="per esempio  *.tmp; node_modules; Thumbs.db" FontSize="11" Foreground="#64748B" VerticalAlignment="Center" Margin="10,0,0,0" TextTrimming="CharacterEllipsis"/>
                        </Grid>
                    </StackPanel>
                    <StackPanel Grid.Column="2" Orientation="Horizontal" VerticalAlignment="Top">
                        <Button x:Name="BtnPickDest" Content="📁 Scegli cartella" Background="#0F4C81" BorderBrush="#0284C7"/>
                    </StackPanel>
                </Grid>

                <!-- PREFERITI RAPIDI -->
                <Grid Grid.Row="2" Margin="0,0,0,10">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="95"/>
                        <ColumnDefinition Width="*"/>
                        <ColumnDefinition Width="Auto"/>
                    </Grid.ColumnDefinitions>
                    <TextBlock Grid.Column="0" Text="PREFERITI:" FontWeight="Bold" FontSize="11" Foreground="#94A3B8" VerticalAlignment="Center"/>
                    <WrapPanel x:Name="PanelFavorites" Grid.Column="1" Orientation="Horizontal" VerticalAlignment="Center"/>
                    <Button x:Name="BtnSaveFavorite" Grid.Column="2" Content="＋ Salva destinazione" Padding="9,4" FontSize="11" Background="#334155" BorderBrush="#475569" ToolTip="Salva la destinazione attuale nei pulsanti preferiti (tasto destro su un preferito per rimuoverlo)"/>
                </Grid>

                <!-- OPZIONI E PULSANTI AGGIUNGI / AVVIA -->
                <Grid Grid.Row="3">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="Auto"/>
                        <ColumnDefinition Width="Auto"/>
                        <ColumnDefinition Width="*"/>
                        <ColumnDefinition Width="Auto"/>
                    </Grid.ColumnDefinitions>

                    <Border Grid.Column="0" Background="#0F172A" BorderBrush="#334155" BorderThickness="1" CornerRadius="6" Padding="10,5" Margin="0,0,8,0">
                        <StackPanel Orientation="Horizontal">
                            <TextBlock Text="Azione:" FontWeight="SemiBold" Foreground="#94A3B8" VerticalAlignment="Center" Margin="0,0,8,0"/>
                            <RadioButton x:Name="RbCopy" Content="COPIA" GroupName="OpMode" IsChecked="True" Margin="0,0,10,0" Foreground="#4ADE80"/>
                            <RadioButton x:Name="RbMove" Content="SPOSTA" GroupName="OpMode" Foreground="#C084FC"/>
                        </StackPanel>
                    </Border>

                    <Border Grid.Column="1" Background="#0F172A" BorderBrush="#334155" BorderThickness="1" CornerRadius="6" Padding="10,5">
                        <StackPanel Orientation="Horizontal">
                            <TextBlock Text="Velocità:" FontWeight="SemiBold" Foreground="#94A3B8" VerticalAlignment="Center" Margin="0,0,8,0"/>
                            <RadioButton x:Name="RbGentle" Content="Delicata" GroupName="SpeedMode" Margin="0,0,10,0" Foreground="#38BDF8" ToolTip="Rallenta apposta, per non disturbare chi usa quel disco o la rete"/>
                            <RadioButton x:Name="RbNormal" Content="Normale" GroupName="SpeedMode" IsChecked="True" Margin="0,0,10,0" ToolTip="Un file alla volta: la migliore per video e file grandi"/>
                            <RadioButton x:Name="RbFast" Content="Veloce" GroupName="SpeedMode" Margin="0,0,10,0" Foreground="#FBBF24" ToolTip="8 file insieme: utile con migliaia di file piccoli"/>
                            <RadioButton x:Name="RbDamaged" Content="Disco danneggiato" GroupName="SpeedMode" Foreground="#FCA5A5" ToolTip="Per salvare i file da un disco rovinato: non insiste sui file illeggibili, li salta, se li ricorda e ti lascia l'elenco. Solo COPIA."/>
                        </StackPanel>
                    </Border>

                    <StackPanel Grid.Column="3" Orientation="Horizontal">
                        <Button x:Name="BtnAddQueue" Content="＋ Aggiungi alla coda" Background="#0284C7" BorderBrush="#38BDF8" Margin="0,0,8,0" Padding="14,7"/>
                        <Button x:Name="BtnRunNow" Content="▶ Avvia subito" Background="#16A34A" BorderBrush="#22C55E" Padding="14,7"/>
                    </StackPanel>
                </Grid>
            </Grid>
        </Border>

        <!-- FASCIA 4: CODA DI TRASFERIMENTO -->
        <Border Grid.Row="4" Background="#1E293B" BorderBrush="#334155" BorderThickness="1" CornerRadius="10" Padding="10" Margin="0,0,0,10">
            <Grid>
                <Grid.RowDefinitions>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="*"/>
                </Grid.RowDefinitions>
                <Grid Grid.Row="0" Margin="0,0,0,8">
                    <Grid.ColumnDefinitions><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
                    <TextBlock Grid.Column="0" Text="CODA DI TRASFERIMENTO" FontWeight="Bold" FontSize="12" Foreground="#94A3B8" VerticalAlignment="Center"/>
                    <StackPanel Grid.Column="1" Orientation="Horizontal">
                        <Button x:Name="BtnRemoveSelected" Content="🗑 Rimuovi selezionato" Padding="9,4" Margin="0,0,6,0"/>
                        <Button x:Name="BtnClearDone" Content="🧹 Pulisci completati" Padding="9,4" Margin="0,0,6,0"/>
                        <Button x:Name="BtnClearAll" Content="✕ Svuota coda" Padding="9,4"/>
                    </StackPanel>
                </Grid>

                <ListView x:Name="LvQueue" Grid.Row="1" Background="#0F172A" Foreground="#E2E8F0" BorderBrush="#334155" BorderThickness="1">
                    <ListView.View>
                        <GridView>
                            <GridViewColumn Header="Tipo" Width="74" DisplayMemberBinding="{Binding TipoLabel}"/>
                            <GridViewColumn Header="Origine" Width="250" DisplayMemberBinding="{Binding OrigineLabel}"/>
                            <GridViewColumn Header="Destinazione" Width="250" DisplayMemberBinding="{Binding DestLabel}"/>
                            <GridViewColumn Header="Azione" Width="68" DisplayMemberBinding="{Binding AzioneLabel}"/>
                            <GridViewColumn Header="Da → A" Width="110" DisplayMemberBinding="{Binding PercorsoLabel}"/>
                            <GridViewColumn Header="Dim." Width="82" DisplayMemberBinding="{Binding SizeLabel}"/>
                            <GridViewColumn Header="Stato" Width="170" DisplayMemberBinding="{Binding Stato}"/>
                        </GridView>
                    </ListView.View>
                </ListView>
            </Grid>
        </Border>

        <!-- FASCIA 5: PROGRESSO LIVE + OPZIONI + CONTROLLI -->
        <Border Grid.Row="5" Background="#1E293B" BorderBrush="#334155" BorderThickness="1" CornerRadius="10" Padding="12">
            <Grid>
                <Grid.RowDefinitions>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="Auto"/>
                </Grid.RowDefinitions>

                <!-- Opzioni + Post-Action -->
                <Grid Grid.Row="0" Margin="0,0,0,8">
                    <Grid.ColumnDefinitions><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
                    <StackPanel Grid.Column="0" Orientation="Horizontal" VerticalAlignment="Center">
                        <CheckBox x:Name="ChkKeepAwake" Content="Impedisci sospensione PC" IsChecked="True" Margin="0,0,14,0"/>
                        <CheckBox x:Name="ChkSound" Content="Suono" IsChecked="True" Margin="0,0,14,0"/>
                        <CheckBox x:Name="ChkNtfy" Content="Notifica telefono (ntfy)" IsChecked="False" Margin="0,0,16,0"/>
                        <TextBlock Text="Al termine:" Foreground="#94A3B8" VerticalAlignment="Center" Margin="0,0,6,0"/>
                        <ComboBox x:Name="CmbPostAction" Width="175" SelectedIndex="0" Background="#E2E8F0" Foreground="#0F172A" FontWeight="SemiBold">
                            <ComboBoxItem Content="Non fare nulla" Foreground="#0F172A"/>
                            <ComboBoxItem Content="Sospendi PC (60s)" Foreground="#0F172A"/>
                            <ComboBoxItem Content="Spegni PC (60s)" Foreground="#0F172A"/>
                        </ComboBox>
                    </StackPanel>
                    <TextBlock x:Name="TxtQueueSummary" Grid.Column="1" Text="Coda vuota" VerticalAlignment="Center" Foreground="#94A3B8" FontSize="12"/>
                </Grid>

                <!-- Barre progresso -->
                <StackPanel Grid.Row="1" Margin="0,0,0,10">
                    <Grid Margin="0,0,0,4">
                        <Grid.ColumnDefinitions>
                            <ColumnDefinition Width="*"/>
                            <ColumnDefinition Width="Auto"/>
                        </Grid.ColumnDefinitions>
                        <TextBlock x:Name="TxtCurrentFile" Grid.Column="0" Text="Pronto." FontSize="12" FontWeight="SemiBold" Foreground="#F8FAFC" TextTrimming="CharacterEllipsis" Margin="0,0,12,0"/>
                        <TextBlock x:Name="TxtLiveMetrics" Grid.Column="1" Text="" FontSize="12" Foreground="#38BDF8" FontWeight="SemiBold"/>
                    </Grid>
                    <Border Background="#0F172A" CornerRadius="5" Height="11" Margin="0,0,0,5" ClipToBounds="True">
                        <ProgressBar x:Name="BarFile" Minimum="0" Maximum="100" Value="0" Background="Transparent" BorderThickness="0" Foreground="#38BDF8"/>
                    </Border>
                    <Border Background="#0F172A" CornerRadius="5" Height="13" ClipToBounds="True">
                        <ProgressBar x:Name="BarTotal" Minimum="0" Maximum="100" Value="0" Background="Transparent" BorderThickness="0" Foreground="#22C55E"/>
                    </Border>
                </StackPanel>

                <!-- Pulsanti principali -->
                <Grid Grid.Row="2">
                    <StackPanel Orientation="Horizontal">
                        <Button x:Name="BtnStartQueue" Content="▶ AVVIA CODA" Background="#16A34A" BorderBrush="#22C55E" Padding="18,8" FontSize="13" Margin="0,0,8,0"/>
                        <Button x:Name="BtnStopQueue" Content="■ INTERROMPI" Background="#B91C1C" BorderBrush="#EF4444" Padding="16,8" FontSize="13" IsEnabled="False" Margin="0,0,8,0"/>
                        <Button x:Name="BtnSimulate" Content="🧪 Simula (a vuoto)" Background="#334155" BorderBrush="#64748B" Padding="12,8" ToolTip="Verifica quanti file verrebbero copiati e quanti saltati senza modificare nulla"/>
                    </StackPanel>
                    <StackPanel Orientation="Horizontal" HorizontalAlignment="Right">
                        <Button x:Name="BtnOpenLogs" Content="📂 Apri cartella Log" Padding="12,7"/>
                    </StackPanel>
                </Grid>
            </Grid>
        </Border>
    </Grid>
</Window>
"@


# ==============================================================================
# DIALOGHI
# ==============================================================================
function New-FinestraDaXaml {
    param([string]$Xaml, $Owner = $null)
    $w = [Windows.Markup.XamlReader]::Load([System.Xml.XmlReader]::Create((New-Object System.IO.StringReader $Xaml)))
    if ($null -ne $Owner) { $w.Owner = $Owner }
    return $w
}

function New-Pennello { param([string]$Colore) return [Windows.Media.BrushConverter]::new().ConvertFromString($Colore) }

function Select-FilesGui {
    $dlg = New-Object Microsoft.Win32.OpenFileDialog
    $dlg.Title = 'Scegli uno o più FILE di partenza'; $dlg.Multiselect = $true; $dlg.CheckFileExists = $true
    if ($dlg.ShowDialog() -eq $true) { return @($dlg.FileNames) }
    return @()
}

function Show-InputPromptDialog {
    param([Parameter(Mandatory)]$Owner, [string]$Title, [string]$Prompt, [string]$DefaultValue = '')
    $w = New-FinestraDaXaml $script:InputXaml $Owner
    $w.Title = $Title; $w.FindName('TxtPrompt').Text = $Prompt
    $txt = $w.FindName('TxtVal'); $txt.Text = $DefaultValue; $txt.SelectAll(); [void]$txt.Focus()
    $w.FindName('BtnOk').Add_Click({ $w.DialogResult = $true })
    if ($w.ShowDialog() -eq $true) { return $txt.Text.Trim() }
    return $null
}

function Show-PostActionCountdown {
    param([Parameter(Mandatory)]$Owner, [Parameter(Mandatory)][ValidateSet('SLEEP', 'SHUTDOWN')][string]$Mode)
    $w = New-FinestraDaXaml $script:CountdownXaml $Owner
    $txtSub = $w.FindName('TxtActionSub')
    $verb = if ($Mode -eq 'SHUTDOWN') { 'spento' } else { 'messo in sospensione' }
    $st = @{ Secs = 60; Outcome = 'CANCEL' }
    $txtSub.Text = "Il PC verrà $verb tra 60 secondi..."
    $dt = New-Object System.Windows.Threading.DispatcherTimer
    $dt.Interval = [TimeSpan]::FromSeconds(1)
    $dt.Add_Tick({
        $st.Secs--
        $txtSub.Text = "Il PC verrà $verb tra $($st.Secs) secondi..."
        if ($st.Secs -le 0) { $dt.Stop(); $st.Outcome = 'EXECUTE'; $w.Close() }
    })
    $w.FindName('BtnExecNow').Add_Click({ $st.Outcome = 'EXECUTE'; $w.Close() })
    $w.FindName('BtnCancelAction').Add_Click({ $w.Close() })
    $w.Add_Closing({ $dt.Stop() })
    $dt.Start(); [void]$w.ShowDialog()
    return $st.Outcome
}

function Show-ReadmeDialog {
    param([Parameter(Mandatory)]$Owner)
    $w = New-FinestraDaXaml $script:ReadmeXaml $Owner
    $w.FindName('BtnCloseReadme').Add_Click({ $w.Close() })
    [void]$w.ShowDialog()
}

# Sfoglia qualunque cartella: dischi interni, USB, dischi di rete, \\server\cartella
function Show-FolderDialog {
    param([Parameter(Mandatory)]$Owner, [string]$StartPath = '', [string]$Titolo = 'Scegli la cartella', $Dischi = @())
    $win2 = New-FinestraDaXaml $script:BrowserXaml $Owner
    $win2.Title = $Titolo
    $b = @{}
    foreach ($n in 'TxtCurrentPath', 'TxtFreeSpace', 'PanelDrives', 'LstFolders', 'BtnUp', 'BtnNewFolder', 'BtnRefresh', 'PanelNewFolder', 'TxtNewFolderName', 'BtnCreateConfirm', 'BtnCreateCancel', 'BtnUseFolder', 'BtnCancel') { $b[$n] = $win2.FindName($n) }
    $st = @{ Qui = ''; Scelta = $null }

    $apri = {
        param([string]$Dove)
        $p = ConvertTo-PercorsoPulito $Dove
        $win2.Cursor = [Windows.Input.Cursors]::Wait
        try {
            if (-not $p) { throw "Scrivi un percorso completo, per esempio D:\Foto oppure \\server\cartella" }
            $dirs = @(Get-ChildItem -LiteralPath $p -Directory -ErrorAction Stop | Sort-Object Name)
            $st.Qui = $p
            $b.LstFolders.Items.Clear()
            foreach ($d in $dirs) { [void]$b.LstFolders.Items.Add($d.Name) }
            $sp = [Trasf.Motore]::Spazio($p)
            $b.TxtFreeSpace.Text = if ($sp) { "Liberi: $(Format-Size $sp[0])" } else { 'Liberi: N/D' }
        }
        catch { [void][System.Windows.MessageBox]::Show($win2, "Non riesco ad aprire questa cartella:`n$($_.Exception.Message)", 'Cartella non aperta', 'OK', 'Warning') }
        finally { $win2.Cursor = $null }
        $b.TxtCurrentPath.Text = $st.Qui
        $b.BtnUp.IsEnabled = ($st.Qui -and -not (Test-IsRadice $st.Qui)); $b.BtnUseFolder.IsEnabled = [bool]$st.Qui; $b.BtnNewFolder.IsEnabled = [bool]$st.Qui
    }
    foreach ($k in $Dischi) {
        $x = New-Object System.Windows.Controls.Button
        $x.Content = "$($k.Nome.Substring(0, 2)) $(if ($k.Etichetta.Length -gt 16) { $k.Etichetta.Substring(0, 15) + [char]0x2026 } else { $k.Etichetta })"
        $x.Tag = $k.Nome; $x.Background = New-Pennello '#0F4C81'; $x.BorderBrush = New-Pennello '#0284C7'
        $x.Padding = New-Object System.Windows.Thickness(10, 4, 10, 4); $x.Margin = New-Object System.Windows.Thickness(0, 0, 6, 6)
        $x.Add_Click({ param($sender, $e) & $apri $sender.Tag })
        [void]$b.PanelDrives.Children.Add($x)
    }
    $b.TxtCurrentPath.Add_KeyDown({ param($sender, $e) if ($e.Key -eq 'Return') { $e.Handled = $true; & $apri $b.TxtCurrentPath.Text } })
    $b.BtnUp.Add_Click({ & $apri (Split-Path -Path $st.Qui -Parent) })
    $b.BtnRefresh.Add_Click({ & $apri $st.Qui })
    $b.LstFolders.Add_MouseDoubleClick({ if ($null -ne $b.LstFolders.SelectedItem) { & $apri ($st.Qui.TrimEnd('\') + '\' + $b.LstFolders.SelectedItem) } })
    $b.BtnNewFolder.Add_Click({ $b.PanelNewFolder.Visibility = 'Visible'; $b.TxtNewFolderName.Text = ''; [void]$b.TxtNewFolderName.Focus() })
    $b.BtnCreateCancel.Add_Click({ $b.PanelNewFolder.Visibility = 'Collapsed' })
    $b.BtnCreateConfirm.Add_Click({
        $nome = $b.TxtNewFolderName.Text.Trim()
        if (-not $nome) { return }
        if ($nome.IndexOfAny([System.IO.Path]::GetInvalidFileNameChars()) -ge 0) { [void][System.Windows.MessageBox]::Show($win2, 'Il nome contiene caratteri che Windows non accetta.', 'Attenzione', 'OK', 'Warning'); return }
        try {
            $nuova = $st.Qui.TrimEnd('\') + '\' + $nome
            [void][System.IO.Directory]::CreateDirectory($nuova)
            $b.PanelNewFolder.Visibility = 'Collapsed'; & $apri $nuova
        }
        catch { [void][System.Windows.MessageBox]::Show($win2, "Non riesco a creare la cartella:`n$($_.Exception.Message)", 'Errore', 'OK', 'Error') }
    })
    # Se il percorso scritto non e' ancora stato aperto, prima lo si apre (niente sorprese)
    $b.BtnUseFolder.Add_Click({
        if ($b.TxtCurrentPath.Text.Trim().TrimEnd('\') -ine $st.Qui.TrimEnd('\')) { & $apri $b.TxtCurrentPath.Text; return }
        $st.Scelta = $st.Qui; $win2.DialogResult = $true
    })
    $inizio = ConvertTo-PercorsoPulito $StartPath
    if ($inizio) { $inizio = [Trasf.Motore]::Esistente($inizio) }
    if (-not $inizio) { $inizio = [Environment]::GetFolderPath('UserProfile') }
    $win2.Add_ContentRendered({ & $apri $inizio })
    if ($win2.ShowDialog() -eq $true) { return $st.Scelta }
    return $null
}

# Riepilogo prima di partire. Restituisce $true solo se l'utente preme il pulsante di avvio.
function Show-Riepilogo {
    param([Parameter(Mandatory)]$Owner, [object[]]$Lavori, [hashtable]$Piani, [switch]$SoloControllo)
    $w = New-FinestraDaXaml $script:RiepilogoXaml $Owner
    $u = @{}; foreach ($n in 'TxtTitolo', 'PanelLavori', 'PanelSpazio', 'PanelDiversi', 'TxtDiversi', 'TxtElencoDiversi', 'RbLascia', 'RbSostituisci', 'TxtAvvisi', 'BoxAvvisi', 'BtnVia', 'BtnNo', 'ChkRiprova') { $u[$n] = $w.FindName($n) }
    $riga = { param($Pannello, [string]$Testo, [string]$Colore, [double]$Dim = 13, [switch]$Grassetto)
        $t = New-Object System.Windows.Controls.TextBlock
        $t.Text = $Testo; $t.Foreground = New-Pennello $Colore; $t.FontSize = $Dim; $t.TextWrapping = 'Wrap'
        if ($Grassetto) { $t.FontWeight = 'SemiBold' }
        [void]$Pannello.Children.Add($t) }

    $avvisi = New-Object System.Collections.Generic.List[string]; $blocchi = New-Object System.Collections.Generic.List[string]
    $elenco = New-Object System.Collections.Generic.List[string]
    [long]$totN = 0; [long]$totB = 0; $totDiv = 0; $sposta = $false; $segnati = 0
    foreach ($j in $Lavori) {
        $p = $Piani[$j.Id]
        $nu = $p.Conta('Nuovo'); $ug = $p.Conta('Uguale'); $di = $p.Conta('Diverso')
        $totN += $p.Voci.Count; $totB += $p.PesoTotale; $totDiv += $di
        if ($j.OpMode -eq 'MOVE') { $sposta = $true }
        if ($j.SpeedMode -eq 'DAMAGED') { $segnati += [Trasf.Fragile]::GiaSegnati($p, (Get-RegistroDanni)); $avvisi.Add('Disco danneggiato: i file illeggibili vengono saltati e alla fine trovi l''elenco. Se il disco si blocca del tutto, staccalo, ricollegalo e premi AVVIA CODA: riparte saltando quel file.') }
        $bd = New-Object System.Windows.Controls.Border
        $bd.Background = New-Pennello '#1E293B'; $bd.BorderBrush = New-Pennello '#334155'; $bd.BorderThickness = New-Object System.Windows.Thickness 1
        $bd.CornerRadius = New-Object System.Windows.CornerRadius 8; $bd.Padding = New-Object System.Windows.Thickness 10; $bd.Margin = New-Object System.Windows.Thickness(0, 0, 0, 8)
        $sp = New-Object System.Windows.Controls.StackPanel; $bd.Child = $sp
        & $riga $sp "$($j.AzioneLabel)   $($j.OrigineLabel)" $(if ($j.OpMode -eq 'MOVE') { '#C084FC' } else { '#4ADE80' }) 13 -Grassetto
        & $riga $sp "in   $($j.DestPath)" '#38BDF8' 13
        $dett = "$($p.Voci.Count) file, $(Format-Size $p.PesoTotale)   ·   da copiare: $nu ($(Format-Size $p.Peso('Nuovo')))"
        if ($ug) { $dett += "   ·   già presenti uguali: $ug" }
        if ($di) { $dett += "   ·   già presenti ma diversi: $di" }
        & $riga $sp $dett '#CBD5E1' 12
        if (@($j.Escludi).Count) { & $riga $sp "esclusi ($($j.Escludi -join '; ')): $($p.FileEsclusi) file e $($p.CartelleEscluse) $(if ($p.CartelleEscluse -eq 1) { 'cartella' } else { 'cartelle' })$(if ($j.OpMode -eq 'MOVE') { ', restano nell''origine' })" '#FBBF24' 12 }
        [void]$u.PanelLavori.Children.Add($bd)

        foreach ($e in ($p.Errori | Select-Object -First 5)) { $avvisi.Add($e) }
        if ($p.Errori.Count) { if ($p.Voci.Count -eq 0) { $blocchi.Add("Non riesco a leggere: $($j.OrigineLabel)") } elseif ($j.OpMode -eq 'MOVE') { $avvisi.Add('Alcune parti non si leggono: verrà copiato il resto, ma nessun originale sarà tolto.') } }
        if ($p.Collegamenti) { $avvisi.Add("$($p.Collegamenti) collegamenti a cartelle o file che stanno altrove non verranno seguiti.") }
        if ($p.FilePiuGrande -ge 4GB -and [Trasf.Motore]::Formato($j.DestPath) -eq 'FAT32') { $avvisi.Add("$($j.DestPath) è in formato FAT32: le chiavette in questo formato non accettano file da 4 GB in su.") }
        if ($j.OpMode -eq 'MOVE' -and [Trasf.Motore]::Volume($j.SourcePath) -ieq [Trasf.Motore]::Volume($j.DestPath)) { $avvisi.Add('Origine e destinazione sono sullo stesso disco: con Taglia e Incolla di Windows lo spostamento è immediato. Qui si può fare lo stesso, ma serve copiare tutto.') }
        foreach ($v in ($p.Voci | Where-Object { $_.Stato -eq 'Diverso' } | Select-Object -First 200)) {
            if ($elenco.Count -lt 200) { $elenco.Add("$($v.Rel)    origine: $(Format-Size $v.Len), $($v.Mt.ToLocalTime().ToString('dd/MM/yyyy HH:mm'))    di là: $(Format-Size $v.DLen), $($v.DMt.ToLocalTime().ToString('dd/MM/yyyy HH:mm'))$(if ($v.Nota) { "  ($($v.Nota))" })") }
        }
    }
    $sc = [Trasf.Motore]::Scontri([Trasf.Piano[]]@($Lavori | ForEach-Object { $Piani[$_.Id] }))
    if ($sc.Count) { $blocchi.Add("Due elementi della coda finirebbero nello stesso file ($($sc.Count) casi, per esempio $($sc[0])). Togline uno dalla coda o cambia destinazione.") }

    $u.TxtTitolo.Text = "$(if ($SoloControllo) { 'Simulazione' } else { 'Riepilogo' }): $totN file, $(Format-Size $totB)"
    if ($totDiv) {
        $u.PanelDiversi.Visibility = 'Visible'
        $u.TxtDiversi.Text = $(if ($totDiv -eq 1) { "1 file esiste già nella destinazione, ma è diverso. Cosa faccio?" } else { "$totDiv file esistono già nella destinazione, ma sono diversi. Cosa faccio?" })
        $u.TxtElencoDiversi.Text = ($elenco -join "`r`n") + $(if ($totDiv -gt $elenco.Count) { "`r`n... e altri $($totDiv - $elenco.Count)" })
        if (@($Lavori | Where-Object { $_.Conflitti -eq 'SOSTITUISCI' }).Count -eq $Lavori.Count) { $u.RbSostituisci.IsChecked = $true }
    }
    $aggiorna = {
        $sost = [bool]$u.RbSostituisci.IsChecked; $manca = $false
        $u.PanelSpazio.Children.Clear()
        foreach ($g in ($Lavori | Group-Object { [Trasf.Motore]::Volume($_.DestPath) })) {
            $s = [Trasf.Motore]::Spazio($g.Group[0].DestPath)
            if (-not $s) { $manca = $true; & $riga $u.PanelSpazio "✕  $($g.Group[0].DestPath): destinazione non raggiungibile" '#FCA5A5' 13 -Grassetto; continue }
            [long]$serve = 0; foreach ($j in $g.Group) { $serve += $Piani[$j.Id].SpazioServe($s[2], $sost) }
            $txt = "$($g.Name)   servono $(Format-Size $serve)   ·   liberi ora $(Format-Size $s[0])"
            if ($serve -gt $s[0]) { $manca = $true; & $riga $u.PanelSpazio "✕  $txt   ·   MANCANO $(Format-Size ($serve - $s[0]))" '#FCA5A5' 13 -Grassetto }
            else { & $riga $u.PanelSpazio "✔  $txt   ·   resteranno $(Format-Size ($s[0] - $serve))" $(if ($s[0] - $serve -lt 1GB) { '#FBBF24' } else { '#4ADE80' }) 13 -Grassetto }
        }
        $u.BtnVia.IsEnabled = (-not $manca -and $blocchi.Count -eq 0)
    }
    $u.RbLascia.Add_Checked({ & $aggiorna }); $u.RbSostituisci.Add_Checked({ & $aggiorna })
    & $aggiorna
    if ($sposta) { $avvisi.Insert(0, 'SPOSTA: prima copio tutto, poi controllo, e solo se il controllo riesce tolgo gli originali (non passano dal Cestino).') }
    $testo = @($blocchi | ForEach-Object { "✕  $_" }) + @($avvisi | Select-Object -Unique | ForEach-Object { "•  $_" })
    if ($segnati) { $u.ChkRiprova.Visibility = 'Visible'; $u.ChkRiprova.Content = $(if ($segnati -eq 1) { 'Riprova anche 1 file già segnato come illeggibile (altrimenti lo salto)' } else { "Riprova anche $segnati file già segnati come illeggibili (altrimenti li salto)" }) }
    if ($testo.Count) { $u.BoxAvvisi.Visibility = 'Visible'; $u.TxtAvvisi.Text = $testo -join "`n" }
    if ($SoloControllo) { $u.BtnVia.Visibility = 'Collapsed'; $u.BtnNo.Content = 'Chiudi' }
    elseif ($sposta) { $u.BtnVia.Content = '▶ Parti (copia, controlla, togli originali)'; $u.BtnVia.Background = New-Pennello '#7E22CE'; $u.BtnVia.BorderBrush = New-Pennello '#C084FC' }
    $u.BtnVia.Add_Click({ $w.DialogResult = $true })
    if ($w.ShowDialog() -ne $true) { return $false }
    foreach ($j in $Lavori) { $j.Conflitti = if ($u.RbSostituisci.IsChecked) { 'SOSTITUISCI' } else { 'LASCIA' }; $j.Riprova = [bool]$u.ChkRiprova.IsChecked }
    return $true
}

# ==============================================================================
# IMPOSTAZIONI
# ==============================================================================
function Load-AppConfig {
    param([string]$ConfigPath)
    $c = [PSCustomObject]@{ KeepAwake = $true; PlaySound = $true; SendNtfy = $false; NtfyTopic = ''; CreateSubfolder = $true; Favorites = @(
        [PSCustomObject]@{ Label = 'Desktop'; Path = [Environment]::GetFolderPath('Desktop') },
        [PSCustomObject]@{ Label = 'Documenti'; Path = [Environment]::GetFolderPath('MyDocuments') },
        [PSCustomObject]@{ Label = 'Video'; Path = [Environment]::GetFolderPath('MyVideos') }) }
    if (-not (Test-Path -LiteralPath $ConfigPath -PathType Leaf)) { return $c }
    try {
        $raw = Get-Content -LiteralPath $ConfigPath -Raw -Encoding UTF8 | ConvertFrom-Json
        foreach ($k in 'KeepAwake', 'PlaySound', 'SendNtfy', 'CreateSubfolder') { if ($null -ne $raw.$k) { $c.$k = [bool]$raw.$k } }
        $c.NtfyTopic = [string]$raw.NtfyTopic
        if ($null -ne $raw.Favorites) { $c.Favorites = @($raw.Favorites | Where-Object { $_.Label -and $_.Path } | ForEach-Object { [PSCustomObject]@{ Label = [string]$_.Label; Path = [string]$_.Path } }) }
    } catch {}
    return $c
}

# Il messaggio contiene solo numeri: mai nomi di file o cartelle, perche' passa da un servizio esterno.
function Send-Ntfy {
    param([string]$Topic, [string]$Title, [string]$Message, [string]$Tag)
    try {
        $b = [System.Text.Encoding]::UTF8.GetBytes((@{ topic = $Topic; title = $Title; message = $Message; priority = 3; tags = @($Tag) } | ConvertTo-Json -Compress))
        [void](Invoke-RestMethod -Uri 'https://ntfy.sh' -Method Post -Body $b -ContentType 'application/json; charset=utf-8' -TimeoutSec 10)
    } catch {}
}

# ==============================================================================
# APPLICAZIONE PRINCIPALE WPF
# ==============================================================================
function Start-GuiApp {
    $win = New-FinestraDaXaml $script:MainWindowXaml
    $ui = @{}
    foreach ($m in [regex]::Matches($script:MainWindowXaml, 'x:Name="(\w+)"')) { $n = $m.Groups[1].Value; if ($n -ne 'bd') { $ui[$n] = $win.FindName($n) } }

    $queueItems = New-Object 'System.Collections.ObjectModel.ObservableCollection[PSObject]'
    $ui.LvQueue.ItemsSource = $queueItems

    $configPath = Join-Path $PSScriptRoot 'config.json'
    $cfg = Load-AppConfig -ConfigPath $configPath
    $app = @{
        Files = @(); Cartelle = @(); SuppressSourceTextChange = $false; Config = $cfg
        QueuePath = (Join-Path $PSScriptRoot 'queue.json'); LogsDir = (Join-Path $PSScriptRoot 'logs')
        Ps = $null; Async = $null; Dischi = @(); TaskDischi = $null
        Fase = ''; Lavori = @(); Piani = @{}; TaskPiano = $null; IdxAnalisi = 0; SoloControllo = $false
        UltimoSalva = [datetime]::MinValue; Campioni = (New-Object System.Collections.Generic.Queue[object]); Report = ''
    }
    $ui.ChkKeepAwake.IsChecked = $cfg.KeepAwake; $ui.ChkSound.IsChecked = $cfg.PlaySound
    $ui.ChkNtfy.IsChecked = ($cfg.SendNtfy -and $cfg.NtfyTopic); $ui.ChkCreateSubfolder.IsChecked = $cfg.CreateSubfolder

    $sync = [hashtable]::Synchronized(@{})
    $azzeraSync = {
        $sync.CancelRequested = $false; $sync.CurrentProcess = $null; $sync.TransferredBytes = [long]0; $sync.TotalBytes = [long]0
        $sync.Prog = New-Object Trasf.Avanzamento; $sync.InControllo = $false; $sync.CurrentFileName = ''; $sync.Finito = $false
        $sync.Indice = 0; $sync.Esiti = @(); $sync.JobBase = [long]0; $sync.JobPeso = [long]0; $sync.Durata = ''
        $sync.ConFinestra = $true; $sync.ChiediSalva = $false
    }
    & $azzeraSync

    $avviso = { param([string]$Testo, [string]$Titolo = 'Attenzione', [string]$Icona = 'Warning') [void][System.Windows.MessageBox]::Show($win, $Testo, $Titolo, 'OK', $Icona) }

    $savePrefs = {
        $app.Config.KeepAwake = [bool]$ui.ChkKeepAwake.IsChecked; $app.Config.PlaySound = [bool]$ui.ChkSound.IsChecked
        $app.Config.SendNtfy = [bool]$ui.ChkNtfy.IsChecked; $app.Config.CreateSubfolder = [bool]$ui.ChkCreateSubfolder.IsChecked
        try { Write-FileSicuro $configPath ($app.Config | ConvertTo-Json -Depth 4) } catch {}
    }
    $persistQueue = { $app.UltimoSalva = [datetime]::UtcNow; try { Save-QueueState -QueueItems @($queueItems) -QueuePath $app.QueuePath } catch {} }

    $setSourceText = { param([string]$v) $app.SuppressSourceTextChange = $true; try { $ui.TxtSource.Text = $v } finally { $app.SuppressSourceTextChange = $false } }

    $updateDestFree = {
        $p = ConvertTo-PercorsoPulito $ui.TxtDest.Text
        $s = if ($p) { [Trasf.Motore]::Spazio($p) } else { $null }
        $ui.TxtDestSpace.Text = if ($s) { "Liberi: $(Format-Size $s[0])" } elseif ($p) { 'Non trovata' } else { 'Liberi: --' }
        $ui.TxtDestSpace.Foreground = New-Pennello $(if ($p -and -not $s) { '#FCA5A5' } else { '#22C55E' })
    }
    $scegliDest = { param([string]$Da)
        $c = Show-FolderDialog -Owner $win -StartPath $Da -Titolo 'Scegli la DESTINAZIONE' -Dischi $app.Dischi
        if ($c) { $ui.TxtDest.Text = $c; & $updateDestFree } }

    $updateSummary = {
        $att = @($queueItems | Where-Object { $_.Stato -notlike 'Completato*' })
        $ui.TxtQueueSummary.Text = if ($queueItems.Count -eq 0) { 'Coda vuota' } else { "$($queueItems.Count) in lista, $($att.Count) da eseguire" }
    }

    # --- dischi collegati (letti in sottofondo: un disco di rete spento puo' metterci 20 secondi)
    $refreshDischi = { if ($null -eq $app.TaskDischi) { $ui.TxtConnStatus.Text = '● Cerco i dischi...'; $app.TaskDischi = [Trasf.Motore]::DischiAsync(); $timer.Start() } }
    $disegnaDischi = {
        $ui.PanelDischi.Children.Clear()
        foreach ($k in $app.Dischi) {
            $c = New-FinestraDaXaml $script:CardXaml
            $c.FindName('Nome').Text = "$($k.Nome.Substring(0, 2)) $($k.Etichetta)"
            $c.FindName('Liberi').Text = Format-Size $k.Liberi
            $barra = $c.FindName('Barra'); $barra.Value = $k.UsatoPct
            $barra.Foreground = New-Pennello $(if ($k.UsatoPct -ge 90) { '#EF4444' } elseif ($k.UsatoPct -ge 80) { '#F59E0B' } else { '#22C55E' })
            $c.FindName('Sotto').Text = "$($k.Tipo) · $('{0:N0}' -f $k.UsatoPct)% di $(Format-Size $k.Totale)"
            $c.ToolTip = "$($k.Nome) $($k.Etichetta)`nClic: scegli una cartella di DESTINAZIONE qui`nClic destro: scegli una cartella di PARTENZA qui"
            $c.Tag = $k.Nome
            $c.Add_MouseLeftButtonUp({ param($sender, $e) & $scegliDest $sender.Tag })
            $c.Add_MouseRightButtonUp({ param($sender, $e)
                $x = Show-FolderDialog -Owner $win -StartPath $sender.Tag -Titolo 'Scegli la cartella di PARTENZA' -Dischi $app.Dischi
                if ($x) { & $applyPaths @($x) } })
            [void]$ui.PanelDischi.Children.Add($c)
        }
        $ui.TxtConnStatus.Text = "● $($app.Dischi.Count) dischi collegati"
        & $updateDestFree
    }

    $renderFavorites = {
        $ui.PanelFavorites.Children.Clear()
        foreach ($fav in @($app.Config.Favorites)) {
            $btn = New-Object System.Windows.Controls.Button
            $btn.Content = "★ $($fav.Label)"; $btn.Tag = $fav
            $btn.Background = New-Pennello '#0F172A'; $btn.BorderBrush = New-Pennello '#0284C7'; $btn.Foreground = New-Pennello '#7DD3FC'
            $btn.Padding = New-Object System.Windows.Thickness(9, 3, 9, 3); $btn.Margin = New-Object System.Windows.Thickness(0, 2, 6, 2); $btn.FontSize = 11
            $btn.ToolTip = "$($fav.Path)`nClic: usa come destinazione`nClic destro: togli dai preferiti"
            $btn.Add_Click({ param($sender, $e) $ui.TxtDest.Text = $sender.Tag.Path; & $updateDestFree })
            $btn.Add_MouseRightButtonUp({ param($sender, $e)
                $f = $sender.Tag; $e.Handled = $true
                if ([System.Windows.MessageBox]::Show($win, "Togliere '$($f.Label)' dai preferiti? (La cartella non viene toccata.)", 'Preferiti', 'YesNo', 'Question') -eq 'Yes') {
                    $app.Config.Favorites = @($app.Config.Favorites | Where-Object { $_ -ne $f }); & $savePrefs; & $renderFavorites } })
            [void]$ui.PanelFavorites.Children.Add($btn)
        }
    }

    # --- origine
    $applyPaths = {
        param([string[]]$Paths)
        $f = New-Object System.Collections.Generic.List[string]; $d = New-Object System.Collections.Generic.List[string]
        foreach ($x in $Paths) { $p = ConvertTo-PercorsoPulito $x; if (-not $p) { continue }; if ([System.IO.File]::Exists([Trasf.Motore]::L($p))) { $f.Add($p) } elseif ([Trasf.Motore]::EsisteCartella($p)) { $d.Add($p) } }
        $app.Files = $f.ToArray(); $app.Cartelle = $d.ToArray()
        $tot = $f.Count + $d.Count
        if ($tot -eq 1) { & $setSourceText (@($f) + @($d))[0] }
        elseif ($tot -gt 1) { & $setSourceText (@($(if ($d.Count) { "$($d.Count) cartelle" }), $(if ($f.Count) { "$($f.Count) file" }) | Where-Object { $_ }) -join ' e ') }
        & $riassumiOrigine
    }
    $riassumiOrigine = {
        $ui.TxtSourceSummary.Text = if ($app.Files.Count + $app.Cartelle.Count -eq 0) { 'Nessuna' } else { (@($(if ($app.Cartelle.Count) { "$($app.Cartelle.Count) cartelle" }), $(if ($app.Files.Count) { "$($app.Files.Count) file" }) | Where-Object { $_ }) -join ' + ') -replace '^1 cartelle', '1 cartella' }
    }
    $ui.TxtSource.Add_TextChanged({ if (-not $app.SuppressSourceTextChange) { $app.Files = @(); $app.Cartelle = @(); $ui.TxtSourceSummary.Text = '' } })
    $leggiTestoOrigine = { if ($app.Files.Count + $app.Cartelle.Count -eq 0 -and $ui.TxtSource.Text.Trim()) { & $applyPaths @($ui.TxtSource.Text); if ($app.Files.Count + $app.Cartelle.Count -eq 0) { $ui.TxtSourceSummary.Text = 'Non trovata' } } }
    $ui.TxtSource.Add_LostFocus($leggiTestoOrigine)
    $ui.BtnPickSrcFolder.Add_Click({
        $x = Show-FolderDialog -Owner $win -StartPath $(if ($app.Cartelle.Count -eq 1) { $app.Cartelle[0] } else { '' }) -Titolo 'Scegli la cartella di PARTENZA' -Dischi $app.Dischi
        if ($x) { & $applyPaths @($x) } })
    $ui.BtnPickSrcFiles.Add_Click({ $f = @(Select-FilesGui); if ($f.Count) { & $applyPaths $f } })

    $evidenzia = { param([bool]$Si)
        $ui.BorderSourcePanel.BorderBrush = New-Pennello $(if ($Si) { '#38BDF8' } else { '#334155' })
        $ui.BorderSourcePanel.BorderThickness = New-Object System.Windows.Thickness $(if ($Si) { 2 } else { 1 }) }
    $onOver = { param($sender, $e) if ($e.Data.GetDataPresent([Windows.DataFormats]::FileDrop)) { $e.Effects = 'Copy'; $e.Handled = $true; & $evidenzia $true } }
    $onLeave = { param($sender, $e) & $evidenzia $false }
    $onDrop = { param($sender, $e) & $evidenzia $false
        if (-not $e.Data.GetDataPresent([Windows.DataFormats]::FileDrop)) { return }
        $items = [string[]]$e.Data.GetData([Windows.DataFormats]::FileDrop); $e.Handled = $true
        if ($ui.TxtDest.IsMouseOver -and $items.Count -eq 1 -and [Trasf.Motore]::EsisteCartella($items[0])) { $ui.TxtDest.Text = $items[0]; & $updateDestFree } else { & $applyPaths $items } }
    $win.Add_PreviewDragEnter($onOver); $win.Add_PreviewDragOver($onOver); $win.Add_PreviewDragLeave($onLeave); $win.Add_PreviewDrop($onDrop)

    # --- destinazione
    $ui.BtnPickDest.Add_Click({ & $scegliDest $ui.TxtDest.Text })
    $ui.TxtDest.Add_LostFocus({ & $updateDestFree })
    $ui.BtnSaveFavorite.Add_Click({
        $p = ConvertTo-PercorsoPulito $ui.TxtDest.Text
        if (-not $p) { & $avviso 'Scegli prima una cartella di destinazione.'; return }
        $l = Show-InputPromptDialog -Owner $win -Title 'Nuovo preferito' -Prompt 'Nome breve per il pulsante:' -DefaultValue $(if (Test-IsRadice $p) { $p } else { Split-Path $p -Leaf })
        if (-not $l) { return }
        $app.Config.Favorites = @($app.Config.Favorites | Where-Object { $_.Label -ine $l }) + [PSCustomObject]@{ Label = $l; Path = $p }
        & $savePrefs; & $renderFavorites })

    # Il controllo completo si accende da solo con SPOSTA e torna com'era con COPIA
    $ui.RbDamaged.Add_Checked({ $ui.RbCopy.IsChecked = $true; $ui.RbMove.IsEnabled = $false; $ui.ChkCompleto.IsChecked = $false; $ui.ChkCompleto.IsEnabled = $false })
    $ui.RbDamaged.Add_Unchecked({ $ui.RbMove.IsEnabled = $true; $ui.ChkCompleto.IsEnabled = $true })
    $ui.RbMove.Add_Checked({ $ui.ChkCompleto.IsChecked = $true }); $ui.RbCopy.Add_Checked({ $ui.ChkCompleto.IsChecked = $false })
    foreach ($n in 'ChkKeepAwake', 'ChkSound', 'ChkCreateSubfolder') { $ui[$n].Add_Click({ & $savePrefs }) }
    $ui.ChkNtfy.Add_Click({
        if ($ui.ChkNtfy.IsChecked -and -not $app.Config.NtfyTopic) {
            $t = Show-InputPromptDialog -Owner $win -Title 'Notifica sul telefono' -Prompt 'Nome del tuo canale nell''app ntfy:'
            if ($t) { $app.Config.NtfyTopic = $t } else { $ui.ChkNtfy.IsChecked = $false }
        }
        & $savePrefs })

    $ui.BtnRefreshDisks.Add_Click({ & $refreshDischi })
    $ui.BtnReadme.Add_Click({ Show-ReadmeDialog -Owner $win })
    $ui.BtnServer.Add_Click({
        $h = $ui.TxtServer.Text.Trim().Trim('\')
        if ($h -notmatch '^[\w.\-]+(\\[^"<>|?*:/]+)?$') { & $avviso 'Scrivi il nome o l''indirizzo del computer di rete, per esempio 192.168.1.50 oppure NAS.'; return }
        # Lo apre Esplora file: se serve una password la chiede Windows, non questo programma
        Start-Process -FilePath 'explorer.exe' -ArgumentList "\\$h"
        if ($h -match '\\') { $ui.TxtDest.Text = "\\$h" } })

    # --- coda
    $addCurrent = {
        & $leggiTestoOrigine
        $op = if ($ui.RbMove.IsChecked) { 'MOVE' } else { 'COPY' }
        $vel = if ($ui.RbGentle.IsChecked) { 'GENTLE' } elseif ($ui.RbFast.IsChecked) { 'FAST' } elseif ($ui.RbDamaged.IsChecked) { 'DAMAGED' } else { 'NORMAL' }
        if ($app.Files.Count + $app.Cartelle.Count -eq 0) { & $avviso 'Scegli o trascina prima una cartella o dei file di PARTENZA che esistano.' 'Manca l''origine'; return $false }
        $dst = ConvertTo-PercorsoPulito $ui.TxtDest.Text
        if (-not $dst) { & $avviso "Scegli prima la DESTINAZIONE.`nSe la scrivi a mano serve il percorso completo, per esempio D:\Foto oppure \\server\cartella." 'Manca la destinazione'; return $false }
        $escl = ConvertTo-Esclusioni $ui.TxtEscludi.Text
        if ($escl.Errore) { & $avviso "$($escl.Errore)`n`nEsempio: *.tmp; node_modules; Thumbs.db" 'Controlla Escludi'; return $false }
        $nuovi = @()
        foreach ($g in ($app.Files | Group-Object { [System.IO.Path]::GetDirectoryName($_) })) {
            $nuovi += New-Lavoro -Kind Files -SourcePath $g.Name -FileNames @($g.Group | ForEach-Object { [System.IO.Path]::GetFileName($_) }) -DestPath $dst -OpMode $op -SpeedMode $vel -Completo ([bool]$ui.ChkCompleto.IsChecked)
        }
        foreach ($c in $app.Cartelle) {
            $nome = if (Test-IsRadice $c) { '' } else { [System.IO.Path]::GetFileName($c) }
            # con piu' cartelle insieme la sottocartella si crea sempre, per non mescolarle
            $fin = if ($nome -and ($ui.ChkCreateSubfolder.IsChecked -or $app.Cartelle.Count -gt 1) -and [System.IO.Path]::GetFileName($dst) -ine $nome) { $dst.TrimEnd('\') + '\' + $nome } else { $dst }
            $nuovi += New-Lavoro -Kind Folder -SourcePath $c -DestPath $fin -OpMode $op -SpeedMode $vel -Completo ([bool]$ui.ChkCompleto.IsChecked) -Escludi $escl.Nomi
        }
        $ok = $false
        foreach ($j in $nuovi) {
            $no = Test-Coppia $j.SourcePath $j.DestPath $j.OpMode ($j.Kind -eq 'Files')
            if (-not $no -and @($queueItems | Where-Object { $_.Stato -notlike 'Completato*' -and $_.SourcePath -ieq $j.SourcePath -and $_.DestPath -ieq $j.DestPath -and ($_.FileNames -join '|') -ieq ($j.FileNames -join '|') }).Count) { $no = "È già in coda:`n$($j.OrigineLabel)" }
            if ($no) { & $avviso $no 'Non aggiunto'; continue }
            $queueItems.Add($j); $ok = $true
        }
        & $updateSummary; & $persistQueue
        return $ok
    }
    $ui.BtnAddQueue.Add_Click({ [void](& $addCurrent) })
    $occupato = { if ($app.Fase) { & $avviso 'C''è un trasferimento in corso: prima fermalo con INTERROMPI.' 'In corso' 'Information'; return $true }; return $false }
    $ui.BtnRemoveSelected.Add_Click({ if ($null -eq $ui.LvQueue.SelectedItem -or (& $occupato)) { return }; [void]$queueItems.Remove($ui.LvQueue.SelectedItem); & $updateSummary; & $persistQueue })
    $ui.BtnClearDone.Add_Click({ for ($i = $queueItems.Count - 1; $i -ge 0; $i--) { if ($queueItems[$i].Stato -like 'Completato*') { $queueItems.RemoveAt($i) } }; & $updateSummary })
    $ui.BtnClearAll.Add_Click({ if (& $occupato) { return }; $queueItems.Clear(); & $updateSummary; & $persistQueue })
    $ui.BtnOpenLogs.Add_Click({ [void][System.IO.Directory]::CreateDirectory($app.LogsDir); Start-Process -FilePath 'explorer.exe' -ArgumentList "`"$($app.LogsDir)`"" })

    $fine = {   # torna a riposo
        $app.Fase = ''; $ui.BtnStartQueue.IsEnabled = $true; $ui.BtnRunNow.IsEnabled = $true; $ui.BtnSimulate.IsEnabled = $true; $ui.BtnStopQueue.IsEnabled = $false
        Set-KeepAwake $false; $ui.LvQueue.Items.Refresh(); & $updateSummary; & $persistQueue
    }

    # --- fase 1: conta e confronta (in sottofondo, sola lettura)
    $avviaAnalisi = {
        param([bool]$Solo)
        if ($app.Fase) { return }
        $att = @($queueItems | Where-Object { $_.Stato -notlike 'Completato*' })
        if ($att.Count -eq 0) { & $avviso 'La coda è vuota: aggiungi prima qualcosa da trasferire.' 'Coda vuota' 'Information'; return }
        & $azzeraSync
        $app.Lavori = $att; $app.Piani = @{}; $app.IdxAnalisi = 0; $app.TaskPiano = $null; $app.SoloControllo = $Solo; $app.Fase = 'ANALISI'
        foreach ($j in $att) { $j.Stato = 'In attesa' }
        $ui.BtnStartQueue.IsEnabled = $false; $ui.BtnRunNow.IsEnabled = $false; $ui.BtnSimulate.IsEnabled = $false; $ui.BtnStopQueue.IsEnabled = $true
        $ui.BarFile.Value = 0; $ui.BarTotal.Value = 0; $ui.TxtLiveMetrics.Text = ''
        $timer.Start()
    }
    $passoAnalisi = {
        if ($null -ne $app.TaskPiano) {
            $ui.TxtCurrentFile.Text = "Conto i file e guardo cosa c'è già di là... $($sync.Prog.File)"
            if (-not $app.TaskPiano.IsCompleted) { return }
            $j = $app.Lavori[$app.IdxAnalisi]
            if ($app.TaskPiano.IsFaulted) { $p = New-Object Trasf.Piano; $p.Src = $j.SourcePath; $p.Dst = $j.DestPath; $p.Errori.Add($app.TaskPiano.Exception.InnerException.Message) } else { $p = $app.TaskPiano.Result }
            $app.Piani[$j.Id] = $p; $j.Bytes = $p.PesoTotale; $j.SizeLabel = Format-Size $p.PesoTotale; $j.Stato = 'In attesa'
            $app.TaskPiano = $null; $app.IdxAnalisi++
        }
        if ($sync.CancelRequested) { $ui.TxtCurrentFile.Text = 'Interrotto: non è stato copiato niente.'; & $fine; return }
        if ($app.IdxAnalisi -lt $app.Lavori.Count) {
            $j = $app.Lavori[$app.IdxAnalisi]; $j.Stato = 'Conto i file...'
            $app.TaskPiano = [Trasf.Motore]::AnalizzaAsync($j.SourcePath, $j.DestPath, [string[]]$j.FileNames, [string[]]$j.Finestre, [string[]]$j.Escludi, $sync.Prog)
            return
        }
        $app.Fase = 'RIEPILOGO'
        $ui.LvQueue.Items.Refresh(); $ui.TxtCurrentFile.Text = 'In attesa della tua conferma.'
        $via = Show-Riepilogo -Owner $win -Lavori $app.Lavori -Piani $app.Piani -SoloControllo:$app.SoloControllo
        if ($via) { & $avviaCopia } else { $ui.TxtCurrentFile.Text = 'Pronto. Non è stato copiato niente.'; & $fine }
    }

    # --- fase 2: copia, controllo, eventuale rimozione degli originali
    $avviaCopia = {
        $app.Fase = 'COPIA'; [void][System.IO.Directory]::CreateDirectory($app.LogsDir)
        $ora = Get-Date -Format 'yyyyMMdd_HHmmss'
        $app.Report = Join-Path $app.LogsDir "resoconto_$ora.txt"
        # unita' di lavoro = byte da copiare + byte da rileggere nel controllo completo
        $pesi = @{}; [long]$tot = 0
        foreach ($j in $app.Lavori) {
            $p = $app.Piani[$j.Id]; $sost = $j.Conflitti -eq 'SOSTITUISCI'
            [long]$c = $p.Peso('Nuovo') + $(if ($sost) { $p.Peso('Diverso') } else { 0 })
            [long]$v = if ($j.Completo) { $c + $p.Peso('Uguale') } else { 0 }
            $pesi[$j.Id] = @($c, $v); $tot += $c + $v
        }
        $sync.TotalBytes = $tot; $app.Campioni.Clear()
        if ($ui.ChkKeepAwake.IsChecked) { Set-KeepAwake $true }
        $app.Ps = [powershell]::Create()
        [void]$app.Ps.AddScript({
            param($motore, $sync, $lavori, $piani, $pesi, $log, $report)
            . $motore
            $cron = [System.Diagnostics.Stopwatch]::StartNew(); [long]$base = 0
            for ($i = 0; $i -lt $lavori.Count; $i++) {
                if ($sync.CancelRequested) { break }
                $j = $lavori[$i]; $sync.Indice = $i; $sync.JobBase = $base; $sync.JobPeso = [long]($pesi[$j.Id][0] + $pesi[$j.Id][1])
                $sync.TransferredBytes = $base
                try { $r = Invoke-Trasferimento -Job $j -Piano $piani[$j.Id] -Sync $sync -Base $base -LogFile $log -ReportFile $report }
                catch { $j.Stato = 'Errore'; $r = [PSCustomObject]@{ Esito = 'ERRORE'; Testo = $_.Exception.Message } }
                $sync.Esiti += $r
                $base += $sync.JobPeso; $sync.TransferredBytes = $base; $sync.Prog.Azzera()
                # con un disco scollegato si va avanti lo stesso: gli altri elementi possono stare su dischi sani
            }
            $sync.Durata = '{0:hh\:mm\:ss}' -f $cron.Elapsed
            $sync.Finito = $true
        }).AddArgument((Join-Path $PSScriptRoot 'motore.ps1')).AddArgument($sync).AddArgument($app.Lavori).AddArgument($app.Piani).AddArgument($pesi).AddArgument((Join-Path $app.LogsDir "robocopy_$ora.log")).AddArgument($app.Report)
        $app.Async = $app.Ps.BeginInvoke()
    }
    $passoCopia = {
        if ($sync.ChiediSalva) { & $persistQueue; $sync.ChiediSalva = $false }
        if (([datetime]::UtcNow - $app.UltimoSalva).TotalSeconds -gt 5) { & $persistQueue }
        [long]$fatti = $sync.TransferredBytes + $(if ($sync.InControllo) { $sync.Prog.Byte } else { 0 })
        $adesso = [datetime]::UtcNow
        $app.Campioni.Enqueue(@($adesso, $fatti))
        while ($app.Campioni.Count -gt 2 -and ($adesso - $app.Campioni.Peek()[0]).TotalSeconds -gt 4) { [void]$app.Campioni.Dequeue() }
        $v = $app.Campioni.Peek(); $dt = ($adesso - $v[0]).TotalSeconds
        $vel = if ($dt -gt 0.3) { [math]::Max(0, ($fatti - $v[1]) / $dt) } else { 0 }
        $pct = if ($sync.TotalBytes -gt 0) { [math]::Min(100.0, $fatti * 100.0 / $sync.TotalBytes) } else { 0 }
        $ui.BarTotal.Value = $pct
        $ui.BarFile.Value = if ($sync.JobPeso -gt 0) { [math]::Max(0, [math]::Min(100.0, ($fatti - $sync.JobBase) * 100.0 / $sync.JobPeso)) } else { 0 }
        $eta = if ($vel -gt 1024) { $s = [math]::Min(8640000, ($sync.TotalBytes - $fatti) / $vel); $ts = [TimeSpan]::FromSeconds([math]::Max(0, $s)); if ($ts.TotalHours -ge 1) { '{0}h {1:00}m' -f [int][math]::Floor($ts.TotalHours), $ts.Minutes } else { $ts.ToString('mm\:ss') } } else { '--' }
        $ui.TxtCurrentFile.Text = if ($sync.InControllo) { "Controllo: $($sync.Prog.Corrente)" } else { $sync.CurrentFileName }
        $ui.TxtLiveMetrics.Text = "{0:N0}%  |  {1:N1} MB/s  |  {2} / {3}  |  Manca {4}  |  Elemento {5} di {6}" -f $pct, ($vel / 1MB), (Format-Size $fatti), (Format-Size $sync.TotalBytes), $eta, ($sync.Indice + 1), $app.Lavori.Count
        if (-not $sync.Finito) { return }

        try { [void]$app.Ps.EndInvoke($app.Async) } catch {}
        $app.Ps.Dispose(); $app.Ps = $null
        $es = @($sync.Esiti); $guai = @($es | Where-Object { $_.Esito -ne 'OK' }); $falliti = @($es | Where-Object { $_.Esito -notin 'OK', 'AVVISI' }).Count
        $ann = $sync.CancelRequested
        $sunto = "Finiti: $($es.Count - $falliti) su $($app.Lavori.Count) in $($sync.Durata)$(if ($guai.Count -gt $falliti) { ', con avvisi' })."
        & $fine; & $refreshDischi
        $ui.TxtCurrentFile.Text = if ($ann) { 'Interrotto. Premi AVVIA CODA per riprendere da dove eri.' } else { $sunto + $(if ($guai.Count) { ' Guarda il resoconto.' }) }
        if (-not $ann -and -not $guai.Count) { $ui.BarFile.Value = 100; $ui.BarTotal.Value = 100 }
        if ($ui.ChkSound.IsChecked) { try { [System.Media.SystemSounds]::Asterisk.Play() } catch {} }
        if ($ui.ChkNtfy.IsChecked -and $app.Config.NtfyTopic) { Send-Ntfy -Topic $app.Config.NtfyTopic -Title $(if ($ann) { 'Trasferimento interrotto' } elseif ($guai.Count) { 'Trasferimento finito con avvisi' } else { 'Trasferimento completato' }) -Message $sunto -Tag $(if ($ann -or $guai.Count) { 'warning' } else { 'white_check_mark' }) }
        $dopo = $ui.CmbPostAction.SelectedIndex
        if (-not $ann -and $dopo -in 1, 2) {
            if ((Show-PostActionCountdown -Owner $win -Mode $(if ($dopo -eq 2) { 'SHUTDOWN' } else { 'SLEEP' })) -eq 'EXECUTE') {
                if ($dopo -eq 2) { Start-Process -FilePath 'shutdown.exe' -ArgumentList '/s /t 0' -WindowStyle Hidden }
                else { [void][System.Windows.Forms.Application]::SetSuspendState([System.Windows.Forms.PowerState]::Suspend, $false, $false) }
            }
        }
        elseif (-not $ann -and $guai.Count) {
            $t = (($guai | Select-Object -First 6 | ForEach-Object { "•  $($_.Testo)" }) -join "`n")
            if ([System.Windows.MessageBox]::Show($win, "$sunto`n`nDa guardare:`n$t`n`nApro il resoconto con l'elenco dei file?", 'Finito, con qualcosa da guardare', 'YesNo', 'Warning') -eq 'Yes') { Start-Process -FilePath 'notepad.exe' -ArgumentList "`"$($app.Report)`"" }
        }
    }

    $timer = New-Object System.Windows.Threading.DispatcherTimer
    $timer.Interval = [TimeSpan]::FromMilliseconds(200)
    $timer.Add_Tick({
        if ($null -ne $app.TaskDischi -and $app.TaskDischi.IsCompleted) {
            if (-not $app.TaskDischi.IsFaulted) { $app.Dischi = @($app.TaskDischi.Result) }
            $app.TaskDischi = $null; & $disegnaDischi
        }
        if ($app.Fase -in 'ANALISI', 'COPIA') { $ui.LvQueue.Items.Refresh() }
        if ($app.Fase -eq 'ANALISI') { & $passoAnalisi } elseif ($app.Fase -eq 'COPIA') { & $passoCopia }
        if (-not $app.Fase -and $null -eq $app.TaskDischi) { $timer.Stop() }
    })

    $ui.BtnStartQueue.Add_Click({ & $avviaAnalisi $false })
    $ui.BtnSimulate.Add_Click({ & $avviaAnalisi $true })
    $ui.BtnRunNow.Add_Click({ if (& $addCurrent) { & $avviaAnalisi $false } })
    $ferma = { $sync.CancelRequested = $true; $sync.Prog.Annulla = $true }
    $ui.BtnStopQueue.Add_Click({ $ui.BtnStopQueue.IsEnabled = $false; & $ferma })

    $win.Add_Closing({
        param($sender, $e)
        if ($app.Fase) {
            if ([System.Windows.MessageBox]::Show($win, "Un trasferimento è ancora in corso. Interromperlo e chiudere?`n(Potrai riprenderlo alla prossima apertura.)", 'Conferma chiusura', 'YesNo', 'Warning') -ne 'Yes') { $e.Cancel = $true; return }
            & $ferma
            if ($null -ne $app.Ps) { [void]$app.Async.AsyncWaitHandle.WaitOne(8000) }
            # se il motore non ha risposto in tempo, robocopy non deve restare acceso da solo
            try { if ($sync.CurrentProcess -and -not $sync.CurrentProcess.HasExited) { $sync.CurrentProcess.Kill() } } catch {}
        }
        $timer.Stop(); & $savePrefs; & $persistQueue; Set-KeepAwake $false
    })

    $win.Add_ContentRendered({
        & $renderFavorites; & $refreshDischi
        $salvata = @(Load-QueueState -QueuePath $app.QueuePath)
        if ($salvata.Count) {
            if ([System.Windows.MessageBox]::Show($win, "L'ultima volta sono rimasti $($salvata.Count) trasferimenti non finiti.`n`nLi rimetto in coda? I file già copiati non verranno ricopiati.`n(Con No la lista viene scartata: i tuoi file non si toccano.)", 'Riprendi da dove eri', 'YesNo', 'Question') -eq 'Yes') {
                foreach ($j in $salvata) { $queueItems.Add($j) }
                $ui.TxtCurrentFile.Text = 'Coda ripristinata: premi AVVIA CODA per riprendere.'
            }
            & $updateSummary; & $persistQueue
        }
    })
    [void]$win.ShowDialog()
}

# ==============================================================================
# AVVIO
# ==============================================================================
$unico = $null
try {
    Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Windows.Forms
    . (Join-Path $PSScriptRoot 'motore.ps1')
    $primo = $false
    $unico = New-Object System.Threading.Mutex($true, 'Local\TrasferisciOvunque', [ref]$primo)
    if (-not $primo) { [void][System.Windows.MessageBox]::Show('Trasferisci Ovunque è già aperto: guarda nella barra in basso.', 'Già aperto', 'OK', 'Information'); exit }
    Start-GuiApp
}
catch {
    try { [void][System.Windows.MessageBox]::Show("Errore:`n$($_.Exception.Message)`n`n$($_.ScriptStackTrace)", 'Trasferisci Ovunque', 'OK', 'Error') }
    catch { Write-Host "ERRORE: $($_.Exception.Message)" -ForegroundColor Red; Read-Host 'Premi INVIO per chiudere' }
    exit 1
}
