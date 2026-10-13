# Spot: labrakäynnin tulokset ja seuraavan käynnin valmistelu

Kirjattu 13.10.2026 käyttäjän poistuttua labralta. Fyysinen robotti ei ole nyt
käytettävissä. Tämän kirjauksen yhteydessä ei tehty uusia verkkotarkistuksia.

**Saavutettu:** Spot löytyi verkosta, sen tunniste ja ohjelmistoversio luettiin
julkisella SDK-kutsulla ja Robot Hubin paikalliset yhteysasetukset valmisteltiin.
**Kesken:** Hubin kirjautumisen ja tilatietojen luvun onnistumista ei saatu
todennettua. Ohjausvastuuta, moottorikäynnistystä tai liikettä ei pyydetty.
H1-S ja H2-S ovat edelleen avoimia; Reachyä ei testattu.

Seuraavan käynnin tavoite on **H1-S: toimiva tilan luku → hallinnan hankinta →
seisomaan nousu → yksi pieni vartalon kallistus → erillinen kesken liikkeen
STOP-koe → hallinnan vapautus ja session siivous**. Kävelyreitit,
punnerrusrutiinit ja puheella ohjattu fyysinen trainer kuuluvat myöhempään
P09/H2-S-vaiheeseen.

**Myöhempi valmistelu samana päivänä:** alla oleva ennen labraa tehtävä
ohjelmistopaketti on nyt toteutettu ja testattu. Työpöydän pikakuvake avaa uuden
testatun buildin. [Korjaukset ja testitulokset](SPOT_READBACK_PREPARATION_2026-10-13.md).
Tämä ei muuta käynnin fyysisiä tuloksia; seuraavaksi tarvitaan live-luku-yhteys.

## Mitä toimi ja mitä siitä voi päätellä

| Asia | Havaittu tulos | Hyväksynnän raja |
| --- | --- | --- |
| Verkkoyhteys | Viimeisessä onnistuneessa labratarkistuksessa kone oli verkossa `TP-LINK_C97C_5G`, `192.168.10.101/24`, yhdyskäytävä `192.168.10.1`. Spot vastasi osoitteessa `192.168.10.103`, TCP 443 oli auki. | Käynnin havainto; osoite voi vaihtua DHCP:llä. Robotin Wi-Fi/Ethernet-yhteystapaa ei luettu itsenäisesti. |
| Robotin tunnistus | Julkinen RobotId-kutsu onnistui 13.10.2026 klo 13.55.31 Suomen aikaa: `spot-BD-21510010`, ohjelmisto `5.2.0`, käytetty SDK `5.2.0`. | Vahvistaa oikean laitteen ja ilmoitetun version. Kutsu ei vaadi kirjautumista eikä todista Hubin tilan lukua. |
| Web-hallinta | Käyttäjä vahvisti, että Hubiin tallennetut robotin tunnukset toimivat Spotin web-hallintapaneelissa. | Käyttäjän vahvistus; SDK-kirjautumisen onnistuminen jäi todentamatta. |
| Robot Hub | Testattu build käynnistyi; Spot → Exercise Trainer Software → Hardware avautui. Osoite ja olemassa oleva Python-runtime tallennettiin. Käyttäjä tallensi tunnukset sovellukseen paikallisesti. | Valmistelu onnistui. Liikeprofiili pysyi hyväksymättömänä (`reviewed=false`). Salasanoja ei kirjattu raportteihin. |
| Epäonnistuneen Hub-session siivous | Molempien luku-yhteysyritysten jälkeen Disconnect / Complete cleanup palautti näkymän `No active robot session`; siltaprosesseja ei jäänyt havaittaviksi. | Koskee näitä luku-yhteysyrityksiä. Ei ole fyysisen pysäytyksen tai hankitun ohjausvastuun vapautuksen hyväksyntä. |

Käytetty kokonaisen buildin tunniste:
`04b2ca36a2895ac83efb6eb009cd41c91e838535552c44ddd47a99fe33899fc1`.
Git HEAD oli `0641dadcd1bd54d9461a224f14641767d56948be`; keskeneräiset
P08-Z-muutokset säilytettiin. Sovelluskoodia tai testattua buildia ei muutettu
näissä yhteysyrityksissä eikä tässä dokumentointityössä.

Paikallinen Python on
`C:/Users/samin/Desktop/Gradu/robot-hub/test-results/spot-sdk-setup/venv/Scripts/python.exe`
(Python 3.12.14; bosdyn-api/client/core 5.2.0). Tämä on erillinen kehityskoneen
runtime, joka tarvitaan myös buildia käytettäessä.

## Ongelmat ja niiden varmuus

**Aiemmat verkkoyritykset eivät löytäneet Spotia.** Jaetussa Wi-Fissä ja TP-LINKin
vanhassa `192.168.1.0/24`-verkossa ei saatu Spotin tunnistusta. Spotin oma SSID ei
näkynyt haussa, eikä aiemmin havaittu AP-osoite `192.168.80.3` vastannut.
Muita verkossa näkyneitä laitteita ei tunnistettu tabletiksi tai robotiksi
pelkän IP:n, MAC:n tai ping-vastauksen perusteella.

Vanha `192.168.1.0/24`-LAN oli ristiriidassa Boston Dynamicsin ohjeen kanssa:
verkon pitää välttää Spotin sisäisten /24-verkkojen `192.168.0.x`,
`192.168.1.x`, `192.168.50.x` ja `192.168.80.x` päällekkäisyyttä.
Myöhemmässä onnistuneessa tarkistuksessa koneen LAN oli `192.168.10.0/24`.
Ristiriita on mahdollinen aiempien ongelmien selitys; robotin asetuksia ei luettu
niin kattavasti, että se olisi osoitettu ainoaksi syyksi.
Lähteet: [Prepare Your Network for Spot](https://support.bostondynamics.com/s/article/prepare-your-network-for-spot)
ja [Connect Spot to Your WiFi Network](https://support.bostondynamics.com/s/article/connect-spot-to-your-wifi-network).

**Robot Hubin tilan luku epäonnistui vielä toimivassa verkossa.** Kaksi
Connect / Read state -yritystä päättyi ilmoitukseen
`Read-only connection closed; release is permitted.` Näkyvää Summary-telemetriaa
ei saatu. Toinen yritys sulkeutui noin 17 sekunnissa; käynnillä käytetyn vanhan
buildin ensimmäisen tilanäytteen määräaika oli 15 sekuntia. Sulkemisilmoitus ei tarkoita onnistunutta
kirjautumista tai tilan lukua.

Erillinen, muuttamattoman paketoidun Python-sillan käynnistystarkistus ei tuottanut
ensimmäistä vastausta 45 sekunnissa. Tarkistus päättyi ilman todennettua tilan lukua;
stdin suljettiin, eikä myöhemmässä tarkistuksessa ollut vastaavaa siltaprosessia.
Tästä ei saatu onnistunutta autentikointi- tai release-kuittausta.

**Käynnillä käytetyn vanhan buildin koodista löytyi diagnostiikkavirheitä, mutta varsinainen live-syy
on avoin (HW-S-READBACK-001):**

- Hub ohitti startup-rejection-tuloksen, jos siinä ei ollut komentopyynnön GUIDia.
- ReadOnlyClosed peitti aiemman virhesyyn sulkemisviestillä.
- SDK:n palveluhakemiston haku saattoi käyttää 30 sekunnin oletusaikakatkaisua,
  vaikka Hub odotti ensimmäistä tilaa vain 15 sekuntia.

Nämä ohjelmistokohdat on korjattu uudessa buildissa. Spotin Hub-määräaika on nyt
25 sekuntia, sillan startup-budjetti 20 sekuntia ja yksittäinen RPC enintään
3 sekuntia. Korjausten toiminta oikealla robotilla odottaa seuraavaa käyntiä.

Nämä eivät yksin selitä 45 sekunnin vastaamatonta tarkistusta. Salasanavirhettä,
SDK-yhteensopimattomuutta tai yhtä tiettyä verkkoasetusta ei ole osoitettu
juurisyyksi. Seuraavan kokeen pitää näyttää, missä vaiheessa yhteys pysähtyy.

## Ennen seuraavaa labrakäyntiä: ohjelmistovalmistelu

Valmistelupaketti tehtiin käyttäjän pyynnöstä myöhemmin 13.10.2026. Alla olevat
ohjelmistokohdat ovat **valmiit**; fyysisten arvojen ja robotin yhteyden tarkistus
tehdään edelleen labrassa. Tarkista runtime-polku uudelleen, jos kone vaihtuu.

- [x] Korjaa HW-S-READBACK-001: käsittele ensimmäisen yhteyspyynnön rejection,
  säilytä alkuperäinen virhesyy myös siivouksen jälkeen ja näytä kiinteä,
  salaisuuksista vapaa yhteysvaihe sekä virhekoodi.
- [x] Erottele diagnostiikassa vähintään autentikointi, palveluhakemisto,
  aikasynkronointi, robotin tunnistus, tilan luku ja E-stop-tietojen luku.
  Raakoja SDK-poikkeuksia, tunnuksia tai tokeneita ei tulosteta.
- [x] Aseta RPC-kutsuille ja koko startupille yhteensopivat, rajatut määräajat.
  Pelkkä odotusajan kasvattaminen ei riitä eikä telemetrian kelpoisuusehtoja
  ohiteta.
- [x] Testaa ilman robottia välitön startup-rejection, viivästynyt ensimmäinen
  näyte, RPC-aikakatkaisu, puuttuva/virheellinen telemetria ja epäonnistuneen
  luku-yhteyden siivous. Tarkista muutoksen vaikutus priorisoituun STOPiin,
  session sulkemiseen ja prosessien poistumiseen.
- [x] Rakenna ja tarkista kokonainen Windows-build normaalin testikäytännön mukaan.
  Julkaise se `builds/latest/windows/`-kansioon vasta vaadittujen tarkistusten
  jälkeen; tarkista ja käynnistä työpöydän Robot Hub - Latest Build -pikakuvake.
  Säilytä viimeinen toimiva build, jos uudet tarkistukset epäonnistuvat.
- [x] Varmista ennen lähtöä runtime-polun olemassaolo, SDK 5.2.0, operaattoriohje
  ja alla oleva tulospohja. Täytä robotin fyysiset arvot vasta labrassa.

P08-Z:n keskeneräinen puhetyö säilyy erillisenä hyväksyntänä. H1-S ei tarvitse
puhetta, kielimallia tai pilviyhteyttä. Uuden buildin mahdolliset muut ominaisuudet
pitää silti testata niiden omassa rajauksessa. Yhteiset ohjelmisto-, simulaatio-
ja Windows-äänitarkistukset läpäisivät; oikean käyttäjän puhekoe on edelleen avoin.

## Seuraava labrakäynti: etenemisjärjestys

Käytä tätä käyntikohtaisena tarkistuslistana ja
[Spot-sillan täydellistä H1-S-ohjetta](../../bridges/SPOT.md#h1-s-on-site-steps)
varsinaisena suorituksen ohjeena. Käyttäjä voi toimia operaattorina labran
käytäntöjen mukaan; aiempi opastettu tablettiharjoittelu on kirjattu.

1. **Vahvista verkko ja nykyinen IP.** Tarkista Spotin osoite tabletista,
   hallintapaneelista tai reitittimen DHCP-listasta. Aloita viimeksi toimineesta
   verkkoratkaisusta, jos se on edelleen käytettävissä. Koneen ja robotin
   osoitteiden pitää kuulua saavutettavaan, Spotin sisäverkkojen kanssa
   päällekkäisyydettömään LANiin. `192.168.10.103` on lähtöhavainto;
   `192.168.80.3` koskee aiempaa omaa Wi-Fiä. Tunnista oikea robotti SDK:llä.
2. **Avaa Hubin luku-yhteys hyväksymättömällä profiililla.** Valitse Spot →
   Exercise Trainer Software → Hardware, tarkista host ja Python, tallenna
   tarvittaessa robotin tunnukset vain sovellukseen ja paina Connect / Read state.
   Vaadi näkyvä, toistuvasti päivittyvä Summary: serial/release, mitattu body pitch,
   sample age, time sync, motor state sekä E-stop config/endpoint IDs. Vaadi valmis
   aikasynkronointi ja kelvollinen, tuore telemetria; pelkkä kenttien näkyminen ei
   riitä. Tallenna
   ensimmäisen epäonnistumisen vaihe/virhekoodi. Jos luku ei toimi, tämä käynti
   jatkuu yhteysdiagnostiikkana; liiketestiin ei edetä.
3. **Siivoa luku-yhteys ja hyväksy todellinen profiili.** Paina Disconnect /
   Complete cleanup ja varmista session sekä siltaprosessin poistuminen. Täytä
   identiteetti, pitch-rajat ja tavoite, nopeus ja suurin muutos, timeout,
   freshness ja toleranssit. Vahvista riippumaton hätäpysäytys myös silloin, kun
   SDK omistaa hallinnan. Sen endpoint/heartbeat ja palautumismenettely eivät
   saa perustua oletukseen tabletin STOP-painikkeen riippumattomuudesta.
4. **Yhdistä hyväksytyllä profiililla ja luovuta hallinta hallitusti.** Tabletin
   tai muun nykyisen ohjaajan pitää vapauttaa ohjausvastuu labran menettelyn
   mukaan. Paina Acquire control (explicit handover) vasta tämän jälkeen ja varmista tuore
   omistajuus/keepalive sekä muut valmiusehdot. Hub ei ota leasea väkisin,
   rekisteröi E-stopia eikä käynnistä moottoreita. Tarvittava moottorikäynnistys
   tehdään erikseen labran hyväksytyllä tavalla ja valmius luetaan uudelleen.
   Tarkista tyhjä koealue ja hyväksytty lähtöasento ennen moottorikäynnistystä.
5. **Suorita pieni liikekoe.** Tyhjennä sovittu alue ja ilmoita koe. Paina
   Operator test: stand; vaadi todellinen seisomaan nousu, uusi tilapalaute ja
   command completion. Paina sitten Operator test: reviewed preset yhdelle hyväksytylle
   pienelle pitch-liikkeelle. Kirjaa sekä fyysinen havainto että tuore mitattu
   kulma/komentopalaute. Pelkkä Accepted-kuittaus ei ole Completed.
6. **Tee erillinen kesken liikkeen STOP-koe.** Palauta ensin vartalo hyväksytysti
   neutraaliin asentoon Operator test: stand -toiminnolla ja vaadi uusi
   completion sekä mitattu neutraali pitch. Käynnistä sitten sama rajattu
   pitch-liike ja paina näkyvää STOPia liikkeen aikana. Näin toisto ei ala jo
   saavutetusta tavoitekulmasta ilman todellista liikettä. Käytetty
   `safe_power_off` voi sisältää istumisen tai asennon muutoksen ennen
   moottorien sammumista; varaa tila tälle. Vaadi SDK:n powered-off-palaute,
   uudet erilliset motor-off/body-state-näytteet ja profiilin hyväksytyt
   nopeusrajat. Varmista, ettei viivästynyt komento käynnistä liikettä uudelleen
   pysäytyksen jälkeen. Mittaa fyysinen pysähtyminen sovitulla menetelmällä ja kirjaa
   ajat; Accepted ei ole StopVerified. STOP päättää session; mahdollinen uusi
   liikekoe vaatii ensin vahvistetun siivouksen, uuden yhteyden ja hallinnan
   luovutuksen sekä valmiusehtojen tarkistuksen.
7. **Vapauta hallinta ja päätä koe.** Varmista turvallinen lopputila ja tuore
   pysäytystilan uusintatarkistus. Tee Disconnect / Complete cleanup, varmista
   lease-palautuksen onnistuminen, session poistuminen ja siltaprosessin
   päättyminen ennen hallinnan palauttamista tai uuden session avaamista.
   Epäselvän pysähtymisen, yhteyskatkon tai hallinnan menetyksen yhteydessä käytä
   tarkistettua riippumatonta hätäpysäytys-/palautumismenettelyä. Älä kuittaa
   H1-S:ää läpäistyksi epäselvän tuloksen perusteella.

### Labrassa täytettävä liikeprofiili

| Kentät | Todellinen arvo / tarkistaja / perustelu |
| --- | --- |
| `expected_serial`, `expected_version`, `sdk_version` | Lähtöhavainnot `spot-BD-21510010`, `5.2.0`, `5.2.0`; tarkistetaan uudelleen |
| `joint`, `units`, `stand_preset`, body `preset` | `body_pitch`, `rad`, `stand`; erillinen hyväksytty body-preset |
| `minimum`, `maximum`, `target`, `rate`, `maximum_delta` | Täytetään; kulmat rad, nopeus rad/s, muutos rad; myös neutral/stand-siirtymä mahtuu rajoihin |
| `timeout`, `freshness`, `tolerance` | Täytetään; ajat s, kulmatoleranssi rad |
| `estop_config_id`, `estop_endpoint_id`, `estop_verified` | Täytetään readbackista ja riippumattoman hätäpysäytyksen tarkistuksesta |
| `stop_mode`, `stop_reviewed`, `stop_samples`, `stop_velocity_tolerance` | `safe_power_off`; tarkistettu menettely ja näytemäärä; raja tarkistetaan erikseen lineaarisille (m/s) ja kulmanopeuskomponenteille (rad/s) |
| `identity_reviewed`, `reviewed`, profiilin versio | Hyväksytään vasta edellisten tarkistusten jälkeen |

Fyysisiä lukuarvoja ei päätellä simulaatiosta tai testidoubleista.

## Tulospohja seuraavaa käyntiä varten

Kirjaa toteutuneet tiedot päivättyyn H1-S-raporttiin. Salasanoja, tokeneita tai
raakoja tunnuksia sisältäviä SDK-lokeja ei liitetä näyttöön.

| Kirjattava asia | Tulos |
| --- | --- |
| Päivä, kellonaika/aikavyöhyke, operaattori, tila ja hätäpysäytysjärjestely | |
| Kokonaisen buildin hash, SDK/Python, profiilin versio | |
| Verkko, koneen IP/maski, robotin IP ja serial/release | |
| Readback: pitch, sample age, time sync, motor state, E-stop IDs | |
| Luku-yhteyden cleanup ja mahdollinen vaihe/virhekoodi | |
| Hallinnan luovutus, Acquire/keepalive ja ulkoinen moottorikäynnistys | |
| Stand ja pieni pitch: pyynnöt/kuittaukset, mitatut näytteet, fyysinen havainto | |
| STOP-toisto: painallus, kuittaus, powered-off/StopVerified, fyysinen pysähtyminen ja mittausmenetelmä | |
| Turvallinen lopputila, lease-palautus, session/prosessin poistuminen | |
| H1-S läpäisty / epäonnistui / keskeytetty; syy ja seuraava tehtävä | |

Tavoite täyttyy vasta liikkeen, pysäytyksen ja siivouksen hyväksynnällä samalle
buildille ja profiilille. Pelkkä verkon tai tilan luvun onnistuminen kirjataan
osatulokseksi. H2-S ja Reachyn hyväksynnät säilyvät erillisinä.

## Näyttö ja jatkumo

- [Käynnin yksityiskohtainen yhteysyritysten loki](SPOT_DISCOVERY_2026-10-13.md)
  säilyttää myös aiemmat epäonnistuneet verkkotarkistukset.
- Paikalliset, Gitistä ohitetut tiedostot:
  `test-results/spot-sdk-setup/discovery-20261013-client-retry.json`,
  `identity-20261013-client-retry.json` ja `hub-client-retry-closed.png`.
- [H1-S-operaattoriohje](H1_SPOT_OPERATOR.md),
  [H1-valmistelutiedot](H1_PREPARATION.md) ja
  [tunnettu HW-S-READBACK-001](../status/KNOWN_ISSUES.md).
- [Nykytila](../status/CURRENT.md) ja [yhteinen tiekartta](../status/ROADMAP.md).
  Yhteyskorjaus on valmisteltu ennen seuraavaa labrakäyntiä; fyysisiä portteja ei
  suljeta kotona tehdyillä testeillä.
