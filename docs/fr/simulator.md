# Simulateur X2 · exécutable portable

[中文](../zh-CN/simulator.md) | [English](../en/simulator.md) | **Français**

Le simulateur Windows est distribué sous forme d’un EXE unique. Il affiche un panneau de débogage permanent et une vue de scène séparée, et écoute sur `127.0.0.1:9002`. Testez les actions dans le panneau de commandes. Les conversations vocales nécessitent [l’agent Python](../../example/x2_agent/docs/fr/README.md), lancé séparément.

Au premier lancement, les ressources Unity sont extraites dans `%LOCALAPPDATA%\UnityPortable` ; les lancements suivants réutilisent le cache. Le simulateur fonctionne sans installation de Unity ou Python. Configurez séparément les dépendances et identifiants de l’agent.

## Exécution

Le lancement normal utilise une fenêtre de **2400×1440**, réduite et centrée dans la zone de travail disponible sur les petits écrans. La fenêtre reste redimensionnable, avec des textes, boutons et états plus grands. Les arguments explicites `-screen-width`, `-screen-height` ou de mode de fenêtre restent prioritaires.

Le titre Windows et celui de l’interface sont **X2 养老仿真工作台**. La barre de titre native est masquée ; les boutons de réduction, d’agrandissement/restauration et de fermeture sont intégrés en haut à droite. Faites glisser le titre pour déplacer la fenêtre, double-cliquez pour l’agrandir/restaurer, ou tirez un bord pour la redimensionner.

La barre de titre utilise l’icône de l’application et sépare le nom, le sélecteur jour/nuit et les commandes de fenêtre ; elle passe sur deux lignes dans une fenêtre étroite. **日间 / 夜间** change simultanément les couleurs de l’interface, l’éclairage, le ciel, le paysage de la fenêtre et les lampes intérieures. La nuit conserve un éclairage chaud et la lampe de lecture. La transition est progressive, le jour restaure les réglages d’origine et le choix est mémorisé au redémarrage.

| Élément | Valeur |
|---|---|
| Système | Windows 10/11 x64, .NET Framework 4.x du système |
| Équipement vocal | Microphone et haut-parleurs ; les boutons d’action ne nécessitent pas de microphone |
| Adresse locale | `ws://127.0.0.1:9002/api/V1/open-portal/app/wss/agent-sdk` |
| Authentification | Les clients envoient une signature HMAC ; son contrôle dépend du build Unity |
| Sessions | Huit par défaut ; priorité maximale fixe pour la console, autres priorités réglables |

Gardez la fenêtre ouverte pendant les essais vocaux. Si sa réduction perturbe l’audio ou le réseau, restaurez-la avant de poursuivre le diagnostic. Les boutons de débogage déclenchent des actions sans agent. La chaîne vocale actuelle est semi-duplex.

## Démarrer depuis l’EXE

1. Téléchargez l’EXE portable et son empreinte de la même version depuis [GitHub Releases](https://github.com/Cans518/Unity-Agent-Playground/releases). Les binaires ne sont pas inclus dans le dépôt source. Unity et Python ne sont pas nécessaires pour le simulateur seul.
2. Pour le lanceur de la console, placez l’EXE dans `exe/x2模拟器.exe`. À la racine du dépôt, `Get-FileHash -LiteralPath 'exe/x2模拟器.exe' -Algorithm SHA256` permet de le comparer avec l’empreinte téléchargée. L’EXE peut aussi être lancé depuis un autre dossier.
3. Ouvrez l’EXE, attendez le panneau de travail, puis consultez l’état ou testez les actions dans le panneau de commandes.
4. Pour connecter l’agent d’exemple, exécutez depuis la racine du dépôt :

```powershell
python -m pip install -r example/x2_agent/requirements.txt
python example/x2_agent/demo.py
```

`state=online` confirme la connexion. La démo utilise du texte fixe et les fichiers audio fournis, sans service cloud. Pour les conversations réelles, configurez les clés à partir de `.env.example` selon le [guide Agent](../../example/x2_agent/docs/fr/README.md), arrêtez la démo puis lancez `python example/x2_agent/agent.py`. Fermez la fenêtre pour arrêter le simulateur ; Ctrl+C arrête l’agent.

## Captures du démarrage et de l’exécution

La fenêtre portable affiche la préparation des ressources, la vérification des fichiers et l’ouverture du panneau. La progression correspond à l’étape d’extraction ou de vérification en cours. Un cache valide évite l’extraction ; les ressources endommagées sont automatiquement préparées à nouveau. « 取消启动 », Esc ou le bouton de fermeture annulent le démarrage ; le lanceur termine le nettoyage avant de se fermer.

![Fenêtre réelle du simulateur portable montrant préparation, vérification et ouverture du panneau](../images/startup-window.png)

Sans client connecté, le panneau gauche affiche « 从这里开始 » (commencer ici). « 试试挥手 » essaie un salut sans Agent ; le dialogue vocal nécessite un Agent configuré séparément. Après la connexion, le panneau affiche les transcriptions et réponses.

![Panneau réel sous Windows en mode jour avec guide de démarrage, robot et commandes](../images/workbench-day.png)

« 日间 / 夜间 » dans la barre de titre change simultanément les couleurs de l’interface et l’éclairage de la scène.

![Panneau réel sous Windows en mode nuit avec interface sombre et éclairage intérieur chaud](../images/workbench-night.png)

Ces images sont des captures de fenêtres non retouchées d’une compilation Windows du code actuel, et non des maquettes générées. L’interface est en chinois. Consultez le [registre des images](../images/README.md) pour les détails.

## Points de vue

La console d’interaction (« 交互控制台 ») sépare les informations, la scène et les commandes en trois colonnes. Le panneau Informations (« 运行信息 ») indique la connexion du client, l’entrée audio, le traitement du dialogue et les mouvements/gestes avec des voyants et du texte. Le vert indique un état prêt ou actif, l’ambre une attente ou un traitement, et le gris un état inactif, suspendu ou indisponible. Les erreurs de l’agent et les délais de réponse dépassés créent une notification ; ouvrir Événements l’acquitte sans effacer l’historique.

À gauche, Conversation et Événements affichent les transcriptions et les 48 dernières entrées. La scène occupe le centre. Le panneau de commandes (« 操作控制 »), toujours visible à droite, regroupe l’entrée audio, les caméras, les déplacements, les gestes et les expressions. Les deux panneaux défilent indépendamment ; changer d’onglet d’information ne déplace pas les commandes. **F1** revient à Conversation à gauche. Les fenêtres étroites placent les panneaux sous la scène, puis les empilent verticalement aux plus petites largeurs, sans recouvrement.

La scène représente un salon de résidence pour personnes âgées : parquet clair, coin lecture près des fenêtres, sièges avec accoudoirs, tables à thé et plantes. Le centre reste dégagé pour le robot. Le mobilier est décoratif, sans collision ni évitement automatique ; les ressources se trouvent dans `Assets/SceneEnvironment/CareLounge/`.

La scène utilise 1 unité Unity par mètre, avec le robot de 1,3 mètre comme référence. Les fauteuils mesurent 1,00 mètre et le canapé 0,95 mètre ; leur surface d’assise est à 0,46 mètre. Les plateaux des tables à thé sont à 0,44 mètre. Ces hauteurs partent de la base du mobilier et incluent l’épaisseur du coussin ou du plateau.

Appuyez sur **C** pour changer de vue, ou utilisez les boutons du panneau de commandes :

| Touche | Vue | Comportement |
|---|---|---|
| F2 | Vue générale | Garde le départ et la position actuelle dans le cadre, avec recul automatique |
| F3 | Suivi de face (par défaut) | Laisse une petite liberté de mouvement avant de suivre ; conserve une orientation fixe dans le monde |
| F4 | Suivi latéral | Montre la marche, le déplacement et les rotations de côté |
| F5 | Orbite libre | Maintenez le bouton droit dans la scène pour tourner ; utilisez la molette pour régler la distance |

Dans chaque vue, la molette zoome sur la scène et le glissement avec le bouton gauche ou central déplace le cadrage. Le bouton droit passe en orbite libre depuis l’orientation actuelle, sans devoir appuyer sur F5. Le glissement doit commencer dans la scène ; le défilement des panneaux latéraux ne modifie pas le zoom. **Home** ou « 重置视角 » rétablit la vue prédéfinie et le cadrage automatique du robot entier. Les boutons « 拉近 / 拉远 » règlent aussi la distance. Le zoom manuel permet d’observer les détails.

**W/S** avance/recule, **A/D** tourne à gauche/droite et **Q/E** déplace latéralement le robot. Relâcher une touche déclenche une décélération ; un changement de direction attend un arrêt stable avant d’exécuter la touche encore maintenue. Les limites de commande sont de 0,8 m/s en avant, 0,4 m/s en arrière, 0,3 m/s latéralement et 0,6 rad/s en rotation ; la vitesse réelle dépend du modèle de marche.

L’écran d’expression épouse la surface avant de la tête, avec des bords arrondis, des formes cyan douces, un clignement discret au repos et une bouche animée progressivement pendant la parole. Il suit les mouvements de la tête et conserve l’occlusion normale.

## Modification et compilation

Consultez le [guide Unity](unity.md) pour modifier scènes, caméras, actions ou passerelle. Le mode Play utilise les mêmes raccourcis et commandes Agent. Fermez l’EXE portable avant de passer en mode Play pour éviter un conflit de port.

Unity Build produit un dossier complet contenant l’application et ses ressources. L’[outil d’empaquetage](../../tools/unity-packager/README.md) transforme ce dossier en un EXE unique.
