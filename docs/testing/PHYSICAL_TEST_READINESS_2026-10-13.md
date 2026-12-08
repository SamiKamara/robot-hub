# Robot Hubin laitetestivalmius - 13.10.2026

Paikallisen repon, testatun buildin ja paikallisten testiympäristöjen lukutarkastus.
Tässä työssä ei yhdistetty robottiin, ajettu liikkeitä tai kuitattu H1/H2-hyväksyntää.

## Tiivis raportti

- **Peruslaitekokeiden ohjelmistot ovat valmiit:** samassa testatussa buildissa on
  kummankin robotin Hardware-operaattorinäkymä ja Python-silta. Luku-yhteys ei ota
  ohjausvastuuta tai liikuta. Tarkastetun oikean laiteprofiilin jälkeen Reachyllä
  voidaan kokeilla yhtä jäykkää niveltä, Spotilla explicit lease -ohjausvastuuta,
  standia ja yhtä pientä body_pitch-kallistusta sekä molemmilla STOPia/vapautusta.
- **Aitojen robottien hyväksynnät ovat tekemättä:** H1-R, H1-S, H2-R ja H2-S ovat
  kaikki avoimia. Fyysiset versiot, yhteensopivuus, mittaukset, liikerajat,
  pysäytysmenettely ja turvallinen lopputila on varmistettava oikeilla laitteilla.
  Reachyn palveluportti puuttuu. Spotin nykyinen liiketestisilta vaatii robotin
  version täsmälleen 5.2.0 sekä sarjanumeroltaan täsmäävän tarkastetun profiilin;
  toisella versiolla yhteys on enintään read-only ennen SDK:n sovitusta/testausta.
- **Koko puheohjattu trainer ei vielä ole valmis laitteille:** P09:n fyysinen
  katalogi, Reachyn micro-break/repeat ja Spotin reitit/kävely/body-rutiinit ovat
  kesken. P08:n trainerit on hyväksytty simulaatiorajauksessa. P08-Z:n
  automaattipuhe on lähdekoodissa, mutta lopullinen build/hyväksyntä/julkaisu ja
  todellinen akustinen kokeilu ovat avoimia.
- **Operaattorivalmius on raportoitu:** käyttäjän aiempi Reachy-sovelluksen käyttö
  ja opastettu Spot-tablettiharjoittelu on kirjattu. Käyttäjä voi olla operaattori
  labran sääntöjen mukaan; aiempi kokemattomuusoletus ei ole este. Nämä ulkoisten
  työkalujen kokeet eivät ole Robot Hubin hyväksyntänäyttöä.

## Tarkastettu paikallinen lähtötilanne

- Testatun kokonaisen buildin artifact SHA256:
  `04b2ca36a2895ac83efb6eb009cd41c91e838535552c44ddd47a99fe33899fc1`.
- Build: `C:/Users/samin/Desktop/Gradu/robot-hub/builds/latest/windows/`.
- Työpöydän `Robot Hub - Latest Build.lnk` on olemassa. Sen kohde on tämän buildin
  `RobotHub.exe`, argumentit ovat tyhjät ja työhakemisto on exe:n sisältävä kansio.
  Molemmat polut ovat olemassa. Ohjelmaa ei käynnistetty uudestaan tässä
  dokumentointityössä; aiempi testattu käynnistysnäyttö säilyy WORK_LOGissa.
- Reachyn olemassa oleva testiympäristö:
  `C:/Users/samin/Desktop/Gradu/tmp/robot-hub-reachy-env/Scripts/python.exe`:
  Python 3.14.3, reachy-sdk-api 0.7.3, grpcio 1.76.0, protobuf 6.33.5.
- Spotin olemassa oleva testiympäristö:
  `C:/Users/samin/Desktop/Gradu/robot-hub/test-results/spot-sdk-setup/venv/Scripts/python.exe`:
  Python 3.12.14; bosdyn-client/api/core 5.2.0.
- SETUP.md:n ehdottamia `%LOCALAPPDATA%/RobotHub/Runtimes/reachy|spot/`-ympäristöjä
  ei ole tällä koneella. PDF käyttää yllä olevia olemassa olevia polkuja ja ohjaa
  muilla koneilla runtime-asennukseen. Polut ovat paikallisia, eivät julkaisuun
  sisältyviä Python-asennuksia.
- Reachyn 192.168.1.118 ja Spotin 192.168.80.3 ovat käyttäjän aiemman käynnin
  havaintoja, eivät universaaleja osoitteita tai versiotodisteita.

## Profiilin tarkastuksessa huomioitava havainto

Nykyinen Reachyn Hardware UI näyttää erillisen `STOP stability tolerance (rad)`
-kentän, mutta paketoitu `reachy_bridge.py` käyttää sekä completion- että
STOP-vakauden tarkistuksessa vain `Completion tolerance (rad)` / `tolerance` -arvoa.
Erillinen `stop_tolerance` ei vaikuta Python-sillan tarkistukseen. PDF kertoo tämän
ja edellyttää käytetyn yhden toleranssin hyväksymistä molempiin ennen liikettä.
Tämä on paikallinen koodihavainto, ei robotilla havaittu pysäytysvika.

Lähdekohdat: `unity/Assets/RobotHub/Core/HubShell.Hardware.cs` (kentät) ja
`bridges/reachy_bridge.py` (profiilin validointi sekä tracking/stability/stop_verified).
Packaged Reachy bridge SHA256 on sama kuin lähteen:
`cfecaf959ebf2055010901d470b5ff73a2cb9233b0c9d75b09d9cb45c7b298f8`.
Havainto on kirjattu KNOWN_ISSUES.md:hen jatkotyötä varten; sovelluskoodia ei muutettu.

## Toimitettu ohje

Tuolloin koottu laitetestien PDF-ohje
sisältää yhteisen valmistelun, Reachyn H1-R:n, Spotin H1-S:n, ehdollisen
testivalmiin trainerin H2-ohjeen ja tulospohjan. H2-sivu on tulevan toteutuksen
koemenettely, ei väite nykyisen buildin toiminnallisuudesta. H1 ja H2 tehdään
operaattoritesteinä ennen osallistujia; osallistujat edellyttävät lisäksi P10:n
tutkimus- ja tietojärjestelyt. Todelliset liikerajat, nopeudet ja hyväksymisajat
sovitaan laiteprofiilissa. Nykyinen käyttöpolku on [erillisessä laiteohjeessa](../USING_HARDWARE.md).

## Perusteet ja lähteiden etusija

- [Nykyinen handoff](../status/CURRENT.md), [tiekartta](../status/ROADMAP.md) ja
  [yhteinen suunnitelma](../../PROJECT_PLAN.md): aktiivinen toteutus- ja hyväksyntätila.
- [H1-valmistelu](H1_PREPARATION.md), [Reachyn tarkka H1](H1_REACHY_OPERATOR.md),
  [Spotin tarkka H1 ja SDK-raja](../../bridges/SPOT.md),
  [runtime-asennus](../../bridges/SETUP.md),
  [Reachy API/profiili](../../bridges/reachy_README.md).
- [Operaattorisiltojen ohjelmistonäyttö](P02_ADAPTER_SOFTWARE.md) sekä paikallinen
  `builds/latest/windows/artifact.json`: ohjelmistotestien ja paketin rajaus.
- [Raportoitu labrakäynti](LAB_VISIT_REPORTED_2026-10-03.md): aiemmat IP- ja
  operaattorihavainnot. Sen aikainen Hardware-estoteksti on historiallinen;
  myöhempi CURRENT ja testatun buildin sisältö osoittavat operator-siltojen lisäyksen.
- Molempien moduulien `AGENTS.md` ja `PLAN.md`, alkuperäiset
  `Reachy_conversational_personal_trainer_plan.docx` ja
  `Spot_conversational_exercise_trainer_plan.docx` sekä v2 tutkimus-/ohjaussuunnitelmat
  tarkastettiin skenaarion säilyttämiseksi. Uudempi yhden sovelluksen päätös ohittaa
  alkuperäisten suunnitelmien erillisiä standalone-buildeja koskevan sanamuodon.

Käsikirjoitusta, alkuperäistä lähdeaineistoa, sovellusta tai julkaistua buildia ei
muutettu. Repossa ennestään oleva P08-Z-jatkotyö säilytettiin. Commit/push ei
kuulunut tähän pyyntöön.

## Dokumentin tarkistus

PDF sisältää viisi A4-sivua. ReportLab-tuotos renderöitiin Popplerilla ja kaikki
sivut tarkastettiin kuvina: tekstit, numerointi, asetusrajojen huomautukset ja
tulospohja mahtuvat sivuille ilman päällekkäisyyttä tai leikkautumista. Tekstistä
tarkistettiin sivumäärä/otsikot, numerointi, kriittiset versio-/toleranssirajat ja
merkkien toimivuus. Erillinen Spot/H2-sisältötarkastus vahvisti menettelyn; erillisen
STOP-toiston yhteys/ohjaus/liikkeen käynnistys täsmennettiin uudeksi sessioksi.
