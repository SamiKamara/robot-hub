# Robot Hub seuraavan labratestin valmistelu

Päivitetty 10.11.2026 tällä `C:/Users/samin/`-koneella. Käyttäjä perui tämän
päivän labrakäynnin kiireen vuoksi; uutta käyntipäivää tai fyysisiä tuloksia ei
ole kirjattu. Tämä ohje täydentää [valmisteltua H2-operaattorimenettelyä](H2_TRAINER_OPERATOR.md).

## Valmiina tällä koneella

Työpöydän **Robot Hub - Latest Build** avaa testatun kokonaisen buildin
`a08d610a91f8036d000f6e254e74e8ee20b1c42ad14736797bb209a2639f6607`.
Buildissä on 167 manifestitiedostoa; sekä `builds/windows/` että
`builds/latest/windows/` vastaavat manifestia. Pikakuvakkeen työhakemisto on
ohjelman kansio ja argumentit ovat tyhjät. Normaali käynnistys ja reagoivat
Reachyn/Spotin valikot sekä Hardware-näkymät on tarkistettu.

| Asia | Tämän koneen tila |
| --- | --- |
| Reachyn SDK-ajoympäristö | Asennettu erikseen, Python 3.14.3; ajopolku tallennettu ja nähty sovelluksessa |
| Spotin SDK-ajoympäristö | Asennettu erikseen, SDK 5.2.0 / Python 3.12.14; ajopolku tallennettu ja nähty sovelluksessa |
| Spotin Pythonin pohja | Pysyvä paikallinen kopio; ei riipu Codex-sovelluksen versionumerollisesta asennuskansiosta |
| Spotin aiempi laiteprofiili ja tunnukset | Löytyvät paikallisesti; aiemmat identiteetti-, liike- ja pysäytysasetukset säilytetty |
| Trainer-profiilien luonnokset | Molemmille esitäytetty, edelleen tarkistamatta; liikehyväksyntöjä ei lisätty |
| OpenAI-asetus | Tallennettu avain latautuu sovelluksessa; kummankin Hardware-trainerin oletus on OpenAI ja Voice on päällä. Tässä valmistelussa ei tehty uutta palvelimen yhteyskoetta |
| Windows-ääni | Oletusmikrofonin capture/reopen/stop sekä kahden äänilähdön hiljainen PCM completion/cancellation läpäisivät; tämä ei mittaa puheentunnistuksen laatua tai todista kuuluvaa ääntä labrassa |

Ajopolut ovat paikallisessa `RobotHub/Runtimes/<robotti>/Scripts/python.exe`
-hakemistossa Windowsin LocalAppData-kansion alla. Niitä ei tarvitse kopioida
käsin kenttiin seuraavalla normaalilla käynnistyksellä. Tunnukset, profiilit,
Python-ympäristöt ja niiden varmuuskopiot ovat Git-repon ulkopuolella.

## Ensimmäinen valmistelu robotin kanssa

Täysin valmistelemattoman robotin ensimmäinen käyttöönotto tarvitsee vielä
laitekohtaiset tiedot. Kun alla oleva kertavalmistelu on tehty ja tallennettu,
muuttumaton profiili ladataan ja tarkistetaan normaalissa käynnistyksessä
automaattisesti.

### Spot

1. Avaa **Spot → Exercise Trainer Software → Hardware**. Pysyvä Python-ajopolku,
   vanha laiteprofiili ja tallennettu salasana ovat käytettävissä. Vanha verkko-
   osoite on aikaisemman käynnin havainto; varmista tämän kerran yhteystapa ja
   osoite. Ethernet tarkistetaan ensin, kun sen reitti ja IPv4-asetukset sopivat.
2. Käytä tarvittaessa **Connect / Read state** -diagnostiikkaa kertavalmistelun
   identiteetti-/versiotarkistukseen. Se ei ota hallintaa tai liikuta robottia.
   Säilytä vanha laiteprofiili, kun todellinen robotti ja tarkistettavat tiedot
   täsmäävät. Muuttunut tieto korjataan kyseiseen profiiliin.
3. Avaa **Prepare / repair saved trainer profile**. Harjoitusalueen ja body-rutiinin
   luonnos on esitäytetty aiemman laiteprofiilin versiolla. Tarkista ehdotetun
   alueen, vapaan tilan, liikkeiden ja pysäytyksen sopivuus tässä huoneessa.
   **Operator trial** sallii valmistellun operaattorikokeen ilman ennakkoon
   väitettyä H2-hyväksyntää. Tallenna tarkistettu trainer-asetus vasta tarkistuksen
   jälkeen. LEFT/RIGHT-koordinaatteja tai karttaa ei syötetä normaalissa asetuksessa.
4. Aseta Spot haluttuun CENTER-lähtöpaikkaan ja -suuntaan, valmistele labran
   riippumaton hätäsammutus ja paina **Start hardware trainer**. Sovellus hoitaa
   yhteyden, tarkistukset, sallitun hallinnan/virran/seisomisen, sivupisteiden
   etsinnän ja valmiin puhevuorovaikutuksen. Seuraa ensimmäinen operaattorikoe
   H2-menettelyn mukaan ja kirjaa todellinen liike sekä pysäytys.

Spotin aiemmat onnistuneet H1-peruskokeet säilyvät aiempana näyttönä. Täysi
trainer/navigointi/body-rutiini sekä sovittu muuttuneen H1-pitch-suojan regressio
tarvitsevat edelleen oman fyysisen tarkistuksensa. Manual Control on erillinen
apuohjelma saman Spot-kirjaston sisällä, gradun trainer-arvioinnin ulkopuolella.

### Reachy

13.11.2026 päivitys: [yhden painalluksen oletuskäynnistys](REACHY_ONE_CLICK_2026-11-13.md)
sisältää SDK-ajoympäristön, Reachy 2023:n nivelprofiilin ja puhe-eleet.
Alla oleva käsinvalmistelu koskee omaa laiteprofiilia.

1. Avaa **Reachy → Personal Trainer Software → Hardware**. Python-ajopolku on
   tallennettu. Osoite `192.168.1.118` on aiempi Wi-Fi-havainto, jota voi muuttaa.
   Varmista oikea palveluosoite/-portti ja identiteetti lukuyhteydellä.
2. Täydennä laiteprofiilin todelliset tiedot ja esitäytetty trainer-luonnos:
   kuuden nimetyn nivelen mitatut rajat, lepoasennot, liikesuunnat ja etumerkilliset
   liikevälit, nopeudet ja siirtymärajat sekä pysäytyksen ehdot. Luonnoksen nollat
   estävät liikkeen tarkoituksella. Toimiva vanha sovellus on tekninen lähtökohta;
   sen simulaatiolukuja ei siirretä fyysisiksi kalibroinneiksi.
3. Tarkista käytettävän lähtöasennon, jäykistyksen ja pysäytyksen pitotilan
   sopivuus, tallenna tarkistettu **Operator trial** -trainer-profiili ja käynnistä
   **Start hardware trainer**. Kokeile ja kirjaa H1-R/H2-R-menettelyn mukaiset
   yksittäiset liikkeet ennen koko taukoliikuntarutiinia.

Käyttäjä ei ollut varma, onko toisella koneella valmiita trainer-profiileja.
Niitä ei ole oletettu olemassa oleviksi eikä simulaatioista ole luotu fyysisiä
kalibrointeja. Jos oikea valmisteltu profiili myöhemmin löytyy, sen identiteetti,
käyttötilanne ja kalibrointien alkuperä tarkistetaan ennen käyttöä.

## Seuraavat normaalit käyttökerrat

Kun robotin kertavalmistelu on valmis, yhteys toimii ja lähtötilanne on
valmisteltu, normaali trainer-käynnistys on **robotti → trainer → Hardware →
Start hardware trainer**. Muuttumatonta profiilia ei hyväksytetä joka kerta
uudelleen. Tavallinen Spotin uuden session CENTER-lähtöpisteen tallennus ja
rajattu sivupisteiden etsintä ovat osa automaattista käynnistystä.

Puhe käyttää tämän koneen Windows-oletusmikrofonia ja äänilähtöä sekä valittuja
verkkopalveluja. Jos valittu Local fixture tai Voice Off on tallennettu, se
säilytetään; tässä tarkistuksessa nykyinen Voice-asetus oli On. Puheenkäsittelyn
internetyhteys ja robotin paikallisverkko voivat olla eri reittejä.

Suora Ethernet-kaapeli tarvitsee yhteensopivat IPv4-asetukset molempiin päihin.
Hub ei muuta verkkoasetuksia. Katso [Ethernet-ohje](../architecture/ETHERNET_FIRST.md).
Älä korvaa normaalikäynnistystä H1-diagnostiikan yksittäisillä hallinta-/virta- ja
seisomispainikkeilla, kun valmisteltu trainer-profiili on jo käytössä.

## Tarkistusnäyttö

- Lähdepohja `4a78f2e60987d765bfa527b4062f2415a0cd4489`; Unity- ja bridge-koodi
  eivät muuttuneet tämän koneen valmistelussa. Testityökalun siivouskorjaus on
  erillinen `tools/task.py`-muutos, jota ei paketoida sovellukseen.
- 175 Python/SDK-koetta ja molempien ympäristöjen `pip check` läpäisivät.
- Fast, manual, ethernet, trainer, hardware, integration, molemmat simulation-
  haarat, credentials ja smoke läpäisivät ennen koko buildin siirtoa pikakuvakkeelle.
- Spotin pysyvän Python-pohjan jälkeen 137 Spot/trainer/Ethernet/manual-koetta,
  `pip check` ja paketoidun trainerin 10 tapausta läpäisivät. Varsinainen trainer
  läpäisi myös ensimmäisen uusinnan, jonka komentotulos epäonnistui vasta Windowsin
  väliaikaistiedoston siivoukseen; korjattu uusinta palasi koodilla 0.
- Uusi oikealla Windows-tiedostolukolla tehty siivousregressio ja virheen
  säilyttämisen koe läpäisivät (2 koetta). Siivous odottaa enintään 5 s ja ilmoittaa
  edelleen pysyvän virheen. Yhden vanhan testihakemiston jälkisiivous estyi
  työkalupolitiikkaan; se jäi erilliseksi Temp-testikopioksi.
- Tarkat konekohtaiset tulokset: `test-results/desktop-update-20261110*.json`,
  `test-results/lab-preparation-20261110/`, `trainer.json`, `input-smoke.json` ja
  `output-smoke.json`. Ne ovat teknistä testinäyttöä, eivät osallistuja-aineistoa.

Tämä valmistelu ei sisällä robotin yhteyttä, uutta fyysistä liike-/pysäytyskoetta,
uutta H1/H2-hyväksyntää tai osallistujatestiä. Reachyn ja Spotin fyysiset näytöt
kirjataan edelleen erikseen.
