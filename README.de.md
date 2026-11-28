# GeoImageToKmz Karteneditor

**Anleitungen:** 🇪🇸 [Español](README.md) · 🇬🇧 [English](README.en.md) · 🇫🇷 [Français](README.fr.md) · 🇩🇪 [Deutsch](README.de.md)

Bereiten Sie Karten vor, wählen Sie einen Bereich aus und erstellen Sie eine KMZ-Datei für Ihren Kartenbetrachter oder ein kompatibles Gerät.

## Downloads

- [Linux](https://github.com/munizvega/GeoImageToKmz/releases/download/v1.0.0/GeoImageToKmzMapEditorLinux.zip)
- [Windows](https://github.com/munizvega/GeoImageToKmz/releases/download/v1.0.0/GeoImageToKmzMapEditorWindows.zip)

<nav class="section-index" aria-label="Inhalt des Leitfadens">
  <h2>Inhalt</h2>
  <ul>
    <li><a href="#erste-schritte">Erste Schritte</a></li>
    <li><a href="#garmin-custom-maps">Garmin Custom Maps</a></li>
    <li><a href="#oberflache-und-navigation">Oberfläche und Navigation</a></li>
    <li><a href="#projekte">Projekte</a></li>
    <li><a href="#karten-und-tracks">Karten und Tracks</a></li>
    <li><a href="#kmz-export">KMZ-Export</a></li>
    <li><a href="#kacheln-auswahlen">Kacheln auswählen</a></li>
    <li><a href="#arbeitsablauf-mit-kleinen-kacheln">Arbeitsablauf mit kleinen Kacheln</a></li>
    <li><a href="#arbeitsablauf-mit-grossen-kacheln">Arbeitsablauf mit großen Kacheln</a></li>
    <li><a href="#bereich-anhand-eines-tracks-auswahlen">Bereich anhand eines Tracks auswählen</a></li>
    <li><a href="#ausgabe-und-helligkeitseinstellungen">Ausgabe- und Helligkeitseinstellungen</a></li>
    <li><a href="#sprache-und-temporaere-verzeichnisse">Sprache und temporäre Verzeichnisse</a></li>
    <li><a href="#kartenquellen-und-info">Kartenquellen und Info</a></li>
    <li><a href="#fehlerbehebung">Fehlerbehebung</a></li>
    <li><a href="#entwicklung">Entwicklung</a></li>
  </ul>
</nav>

<h2 id="erste-schritte"><span id="inicio"></span>Erste Schritte</h2>

1. Öffnen Sie den Editor und laden Sie eine oder mehrere georeferenzierte, von GDAL unterstützte Rasterdateien über **Karten laden** oder durch Ziehen in das Fenster.
2. Wenn Sie eine Route verwenden möchten, laden Sie über **Tracks laden** eine GPX-Datei. Damit können Sie eine Karte rund um den Track erstellen.
3. Prüfen Sie die sichtbaren Ebenen, wählen Sie einen Bereich und die Exporteinstellungen aus und legen Sie das KMZ-Ziel fest.
4. Klicken Sie auf **Als KMZ exportieren**, warten Sie auf die Bestätigung und prüfen Sie das Ergebnis im Zielprogramm oder auf dem Zielgerät.

Starten Sie die Anwendung unter Windows über die `.exe`-Datei. Führen Sie sie unter Linux mit `./GeoImageToKmzMapEditor` aus.

![Startbildschirm von GeoImageToKmz Map Editor](src/GeoImageToKmzMapEditor/Help/inicio.png)

<h2 id="garmin-custom-maps"><span id="GarminCustomMaps"></span><span id="garmincustommaps"></span>Garmin Custom Maps</h2>

Diese Anwendung eignet sich gut zum Erstellen von Garmin Custom Maps im KMZ-Format. Die manuelle Erstellung kann mühsam sein, da jedes Gerät eigene Einschränkungen hat. Prüfen Sie die Grenzen Ihres Geräts und passen Sie die Optionen entsprechend an.

Garmin BaseCamp kann dabei helfen: Wenn Sie versuchen, eine Karte mit mehr als der zulässigen Kachelanzahl zu kopieren, wird auf die überschrittene Grenze hingewiesen. Die Anwendung wurde mit einem Garmin Edge 850 getestet, dessen Grenze bei 250 Kacheln liegt. Kompatibilität und Grenzwerte unterscheiden sich je nach Gerät; möglicherweise müssen Sie die Grenzen Ihres Geräts selbst testen.

Da Kachelgröße und -anzahl begrenzt sind, hängen Qualität und Auflösung der Karte von der Kachelanzahl ab. Mehr Kacheln ermöglichen eine größere oder detailliertere Karte: 250 Kacheln auf einem Quadratkilometer liefern mehr Details als 100 Kacheln auf derselben Fläche. Verwenden Sie möglichst viele Kacheln, die Ihr Gerät erlaubt. Sie können entlang der Route sehr kleine Kacheln auswählen und anschließend herauszoomen, um größere Kacheln mit weniger Details für das Umfeld oder mögliche Ausweichrouten hinzuzufügen.

![Mehrere auf der Karte ausgewählte Kacheln](src/GeoImageToKmzMapEditor/Help/teselasvarias.png)

<h2 id="oberflache-und-navigation"><span id="interfaz"></span>Oberfläche und Navigation</h2>

Das Fenster enthält den Projekt-, Karten- und Track-Baum, den zentralen Kartenbetrachter und den Bereich **Exportoptionen**. Die Statusleiste zeigt beispielsweise Koordinaten, Ladefortschritt und Fehler an.

Ziehen Sie die Karte, um sie zu verschieben. Verwenden Sie das Mausrad oder die Schaltflächen **+** und **−** zum Vergrößern und Verkleinern. Mit **Gesamte Karte anzeigen** kehren Sie zur Gesamtansicht zurück. Die angezeigten Koordinaten hängen von der Kartenprojektion ab.

<h2 id="projekte"><span id="proyectos"></span>Projekte</h2>

Unter **Datei** können Sie ein Projekt erstellen, öffnen, speichern oder unter einem neuen Namen speichern. Projekte verwenden die Erweiterung `.gtk`. Im Baum können Sie Elemente umbenennen oder schließen. Beim Schließen mit ungespeicherten Änderungen fragt der Editor, ob Sie diese speichern möchten.

Ein Projekt speichert Verweise auf Dateien und Arbeitseinstellungen, einschließlich ausgewählter Kacheln. Bewahren Sie die ursprünglichen Raster- und GPX-Dateien auf und halten Sie ihre Pfade verfügbar: Ein Projekt zu speichern ist nicht dasselbe wie einen KMZ-Export zu erstellen.

<h2 id="karten-und-tracks"><span id="mapas-tracks"></span>Karten und Tracks</h2>

Verwenden Sie **Karten laden**, um unterstützte Rasterdateien wie `.tif`, `.tiff` oder `.jp2` auszuwählen, und **Tracks laden** für `.gpx`-Dateien. Im Baum können Sie Elemente suchen, ihre Sichtbarkeit ändern und sie schließen. Das Kontextmenü bietet unter anderem die Möglichkeit, den übergeordneten Ordner zu öffnen.

Sichtbare Rasterebenen werden exportiert. Blenden Sie nicht benötigte Ebenen aus und prüfen Sie, ob Karten und Track denselben Bereich abdecken. GPX dient zum Anzeigen der Route und zur Bereichsauswahl; der Track wird nicht automatisch als separate Linie in die KMZ-Datei exportiert.

<h2 id="kmz-export"><span id="exportacion"></span>KMZ-Export</h2>

Wählen Sie unter **Zu exportierender Bereich** eine der folgenden Optionen:

- **Ausgewählte Karten**: verarbeitet die vollständigen sichtbaren Rasterebenen.
- **Ausgewählte Kacheln**: verarbeitet die im Kartenbetrachter ausgewählten rechteckigen Bereiche.
- **Karte auf den Track-Umriss zuschneiden**: verwendet das Rechteck um den Track zuzüglich des angegebenen Randes. Es handelt sich nicht um eine Maske, die exakt dem Routenverlauf folgt.

Geben Sie im Exportbereich den Ordner und Dateinamen ein; falls nötig, wird `.kmz` ergänzt. Klicken Sie auf **Als KMZ exportieren** und beobachten Sie den Gesamtfortschritt und den Fortschritt der einzelnen Schritte. Während der Verarbeitung können Sie **Abbrechen** anfordern. Warten Sie die Abbruchmeldung ab, bevor Sie fortfahren.

<h2 id="kacheln-auswahlen"><span id="teselas"></span>Kacheln auswählen</h2>

Wählen Sie **Ausgewählte Kacheln**. Klicken Sie im Navigationsmodus auf eine Kartenfläche, um sie hinzuzufügen, oder in eine ausgewählte Kachel, um sie zu entfernen. Ziehen Sie die Karte zum Verschieben. Der Zähler zeigt die ausgewählte und die maximal erlaubte Anzahl. Ist das Maximum erreicht, können manuell keine weiteren Kacheln hinzugefügt werden.

Das Raster stellt geografische Bereiche dar: Solange die Größe nicht fixiert ist, bestimmt die Zoomstufe die Abmessungen jeder Fläche am Boden. **Kachelgröße fixieren** übernimmt die geografischen Abmessungen der ersten Auswahl für weitere Auswahlen, auch wenn Sie die Zoomstufe ändern. Deaktivieren Sie die Option, um bei einer anderen Zoomstufe neue Abmessungen auszuwählen; vorhandene Auswahlen bleiben erhalten.

**Kacheln löschen** entfernt die gesamte Auswahl. **Kacheln optimieren** unterteilt ausgewählte Bereiche gleichmäßig und nutzt dabei das verfügbare Maximum. Die Funktion führt keine Kacheln zusammen und erhöht das Maximum nicht. Wenn nicht genügend Plätze verfügbar sind, ändert sich möglicherweise nichts. Die geografische Größe der Auswahl ist nicht mit der **Kachelgröße (px)** identisch, die die Pixelzahl der Ausgabe festlegt.

<h2 id="arbeitsablauf-mit-kleinen-kacheln"><span id="teselas-pequenas"></span>Arbeitsablauf mit kleinen Kacheln</h2>

1. Wählen Sie den Kachelmodus, löschen Sie bei Bedarf die Auswahl und zoomen Sie hinein, bis die Flächen kleine Bereiche abdecken.
2. Wählen Sie die gewünschten Flächen aus. Um ihre geografische Größe beim Navigieren beizubehalten, aktivieren Sie nach der ersten Auswahl **Kachelgröße fixieren**.
3. Prüfen Sie die Abdeckung und den Zähler. Erhöhen Sie bei Bedarf das Maximum oder verkleinern Sie den Bereich. Legen Sie Ziel und Ausgabe fest und exportieren Sie.

Kleine Bereiche ermöglichen eine genauere Auswahl, benötigen jedoch möglicherweise mehr Kacheln. Prüfen Sie die Grenzen des Zielgeräts. Bei gleicher Pixelgröße der Ausgabe kann eine Kachel, die weniger Gelände abdeckt, mehr Details erhalten, sofern die Auflösung des Quellbilds ausreicht. Wählen Sie beispielsweise zuerst kleine Kacheln entlang des Tracks aus. Deaktivieren Sie danach die Fixierung, zoomen Sie heraus und ergänzen Sie größere, weniger detaillierte Kacheln, um die Abdeckung zu erweitern.

<h2 id="arbeitsablauf-mit-grossen-kacheln"><span id="teselas-grandes"></span>Arbeitsablauf mit großen Kacheln</h2>

1. Löschen Sie die Auswahl und zoomen Sie vor der Auswahl heraus, damit jede Fläche ein größeres Gebiet abdeckt. Fixieren Sie die Größe nach der ersten Auswahl, wenn sie bei Zoomänderungen beibehalten werden soll.
2. Wählen Sie die benötigten Bereiche aus und prüfen Sie, ob sie die geplante Route oder Region abdecken. Eine große Fläche kann Gelände einschließen, das Sie nicht benötigen.
3. Um die Bereiche ohne Änderung der Abdeckung zu unterteilen, klicken Sie auf **Kacheln optimieren** und prüfen Sie den Zähler. Legen Sie anschließend die Ausgabe fest und exportieren Sie.

Für eine andere Größe löschen Sie die Kacheln oder deaktivieren die Fixierung und ändern den Zoom. Die Optimierung erstellt mehr kleine Auswahlen, garantiert jedoch keine bestimmte Anzahl.

<h2 id="bereich-anhand-eines-tracks-auswahlen"><span id="track"></span>Bereich anhand eines Tracks auswählen</h2>

Laden Sie eine GPX-Datei und wählen Sie **Karte auf den Track-Umriss zuschneiden**, den Track und den **Mindestabstand zum Track** in Metern aus. Der Export verwendet das um den Rand vergrößerte Begrenzungsrechteck des Tracks und kann deshalb auch weit von der Route entfernte Bereiche enthalten.

Alternativ können Sie unter **Ausgewählte Kacheln** die Option **Kacheln entlang des Tracks auswählen** aktivieren, den Track und den Rand festlegen und auf **Kacheln auswählen** klicken. Dabei werden Zellen in der Nähe der Route ausgewählt. Die bisherige Auswahl wird ersetzt. Prüfen Sie Karte und Zähler: Sobald das Maximum erreicht ist, werden keine weiteren Kacheln hinzugefügt und ein Teil des Tracks kann unbedeckt bleiben. Passen Sie Zoom, Rand und Maximum an und wiederholen Sie die Auswahl, wenn Sie eine andere Abdeckung benötigen.

![Kachelauswahl entlang eines Tracks](src/GeoImageToKmzMapEditor/Help/seleccion.png)

<h2 id="ausgabe-und-helligkeitseinstellungen"><span id="ajustes-salida"></span>Ausgabe- und Helligkeitseinstellungen</h2>

- **Kachelgröße (px)**: 256 bis 4096; Standardwert 1024. Für Garmin Custom Maps sind 1024 × 1024 Pixel ein gängiger Richtwert. Größere Bilder können an Auflösung verlieren oder von manchen Geräten nicht unterstützt werden.
- **Maximale Kachelanzahl**: 1 bis 1000; Standardwert 250. Sie begrenzt die Auswahl und wird beim Erstellen der KMZ-Datei verwendet. Die Grenzwerte von Garmin Custom Maps hängen vom Modell ab: Manche Geräte unterstützen 100, andere 500 Kacheln, wobei weitere installierte Karten mitzählen. Prüfen Sie die technischen Daten Ihres Geräts; 250 garantiert keine Kompatibilität.
- **JPEG-Qualität (%)**: 1 bis 100 im Hauptbereich. Höhere Werte erhalten in der Regel mehr Details, benötigen jedoch mehr Speicherplatz.
- **Bilder vor dem Erstellen der KMZ aufhellen**: aktiviert Anpassungen für Gamma, Helligkeit und Kontrast. Gamma und Kontrast reichen von 0,1 bis 10, die Helligkeit von 0 bis 100 %. Ein Gammawert über 1 hellt Mitteltöne auf; die Helligkeit hebt dunkle Bereiche an und der Kontrast vergrößert den Unterschied zwischen hellen und dunklen Bereichen.

Die Bildverarbeitung kann langsam sein und viel Arbeitsspeicher sowie Festplattenspeicher benötigen, auch wenn das Endergebnis nur wenige Megabyte groß ist. Testen Sie zunächst einen kleinen Bereich und prüfen Sie Lesbarkeit und Dateigröße, bevor Sie einen großen Bereich erstellen. Im Projekt gespeicherte Einstellungen können die Anfangswerte ändern.

<h2 id="sprache-und-temporaere-verzeichnisse"><span id="directorios"></span>Sprache und temporäre Verzeichnisse</h2>

Wählen Sie unter **Optionen → Sprache** Spanisch, Englisch, Französisch oder Deutsch. Unter **Optionen → Verzeichnisse** können Sie den tatsächlich verwendeten temporären Pfad und den belegten Speicherplatz prüfen. Geben Sie einen eigenen Ordner ein oder wählen Sie ihn aus und klicken Sie auf **Speichern**. **Auf Standard zurücksetzen** stellt den temporären Anwendungsordner wieder her.

**Achtung:** **Temporäres Verzeichnis leeren** löscht Dateien und Ordner im aktuellen temporären Verzeichnis. Verwenden Sie einen eigens dafür vorgesehenen Ordner, der keine persönlichen Daten enthält, und leeren Sie ihn nicht während der Verarbeitung.

<h2 id="kartenquellen-und-info"><span id="fuentes-mapas-acerca"></span>Kartenquellen und Info</h2>

Unter **Hilfe → Karten** öffnet **Spanien** den [Download-Katalog des spanischen Nationalen Geographischen Informationszentrums](https://centrodedescargas.cnig.es/CentroDescargas/catalogo). **Frankreich** öffnet den [BD-ORTHO-Datensatz des französischen IGN](https://cartes.gouv.fr/rechercher-une-donnee/dataset/IGNF_BD-ORTHO). Die Anwendung wurde mit PNOA-`.tif`-Dateien und IGNF-`.jp2`-Dateien getestet.

**Hilfe → Info** zeigt den Urheberhinweis „Erstellt von Antonio Muñiz Vega mithilfe von KI“ und weist darauf hin, dass die Anwendung ohne Gewähr bereitgestellt wird und die Nutzung auf eigene Verantwortung und eigenes Risiko erfolgt. Die Anwendung wird unter der GNU General Public License, Version 3 (GPL-3.0), veröffentlicht. Sie können den [offiziellen Lizenztext](https://www.gnu.org/licenses/gpl-3.0.html) und das [Projekt-Repository auf GitHub](https://github.com/munizvega/GeoImageToKmz) öffnen. Die Anwendung verwendet die Geodatenbibliothek GDAL; besuchen Sie die [offizielle Website](https://gdal.org).

<h2 id="fehlerbehebung"><span id="problemas"></span>Fehlerbehebung</h2>

- **Keine sichtbaren Ebenen:** Laden Sie eine unterstützte Rasterdatei und aktivieren Sie deren Sichtbarkeit.
- **Keine Kacheln oder kein Track ausgewählt:** Wählen Sie mindestens eine Fläche aus oder laden und wählen Sie je nach Modus eine GPX-Datei.
- **Ein Teil der Route fehlt:** Prüfen Sie Abdeckung und Zähler im Kartenbetrachter. Ändern Sie Zoom, Rand oder Maximum und führen Sie die Auswahl erneut aus.
- **Laden oder Export nicht möglich:** Prüfen Sie, ob die Dateien vorhanden und georeferenziert sind, sowie Berechtigungen, Ausgabepfad, freien temporären Speicherplatz und die Fehlermeldung. Verwenden Sie ein temporäres Verzeichnis mit ausreichend freiem Speicher.
- **Die KMZ-Datei sieht anders aus als erwartet:** Prüfen Sie sichtbare Ebenen, Bereich und Koordinatenreferenzsystem. Testen Sie Kachelgröße, Qualität und Helligkeit im Zielprogramm oder auf dem Zielgerät.

<h2 id="entwicklung">Entwicklung</h2>

Diese eigenständige .NET-Lösung enthält die Verarbeitungsbibliothek und den interaktiven Karteneditor; die ursprüngliche Konsolenanwendung und `TifToKmzUI` sind nicht enthalten.

- `GeoImageToKmzLib`: Verarbeitung geospatialer Bilder, GDAL-Dienstprogramme, Geometrie und KMZ-Exportdienste. Die Namespaces `TifToKmz` und `TifToKmzLib` bleiben aus Gründen der Quellcode- und API-Kompatibilität erhalten.
- `GeoImageToKmzMapEditor`: Avalonia-Desktopeditor und Kartenbetrachter mit Referenz auf `GeoImageToKmzLib`.

Beide Projekte zielen auf .NET 10. Paketversionen und native GDAL-Abhängigkeiten bleiben wie in den Quellprojekten. Die konfigurierten GDAL-Runtime-Pakete unterstützen `linux-x64` und `win-x64`.

Führen Sie Build und Anwendung im Repository-Stammverzeichnis (dem Verzeichnis mit `README.md`) aus:

```bash
dotnet build src/GeoImageToKmz.slnx -c Release
dotnet run --project src/GeoImageToKmzMapEditor/GeoImageToKmzMapEditor.csproj
```

Veröffentlichen Sie für das Zielbetriebssystem und die Zielarchitektur, damit die passende native GDAL-Runtime enthalten ist:

```bash
dotnet publish src/GeoImageToKmzMapEditor/GeoImageToKmzMapEditor.csproj -c Release -r linux-x64 --self-contained true -o src/artifacts/publish/linux-x64
dotnet publish src/GeoImageToKmzMapEditor/GeoImageToKmzMapEditor.csproj -c Release -r win-x64 --self-contained true -o src/artifacts/publish/win-x64
```