# Simulateur X2 · exécutable portable

[中文](../zh-CN/simulator.md) | [English](../en/simulator.md) | **Français**

Le simulateur Windows est distribué sous forme d’un EXE unique. Il affiche un panneau de débogage permanent et une vue de scène séparée, et écoute sur `127.0.0.1:9002`. Testez les actions dans le panneau de commandes. Les conversations vocales nécessitent [l’agent Python](../../example/x2_agent/docs/fr/README.md), lancé séparément.

Au premier lancement, les ressources Unity sont extraites dans `%LOCALAPPDATA%\UnityPortable` ; les lancements suivants réutilisent le cache. Le simulateur fonctionne sans installation de Unity ou Python. Configurez séparément les dépendances et identifiants de l’agent.

## Exécution

| Élément | Valeur |
|---|---|
| Système | Windows 10/11 x64, .NET Framework 4.x du système |
| Équipement vocal | Microphone et haut-parleurs ; les boutons d’action ne nécessitent pas de microphone |
| Adresse locale | `ws://127.0.0.1:9002/api/V1/open-portal/app/wss/agent-sdk` |
| Authentification | Les clients envoient une signature HMAC ; son contrôle dépend du build Unity |
| Sessions | Huit par défaut ; priorité maximale fixe pour la console, autres priorités réglables |

Gardez la fenêtre ouverte pendant les essais vocaux. Si sa réduction perturbe l’audio ou le réseau, restaurez-la avant de poursuivre le diagnostic. Les boutons de débogage déclenchent des actions sans agent. La chaîne vocale actuelle est semi-duplex.

## Démarrer depuis l’EXE

1. Téléchargez l’EXE portable et son empreinte de la même version depuis [GitHub Releases](https://github.com/AgiBot-Community/Unity-Agent-Playground/releases). Les binaires ne sont pas inclus dans le dépôt source. Unity et Python ne sont pas nécessaires pour le simulateur seul.
2. Pour le lanceur de la console, placez l’EXE dans `exe/x2模拟器.exe`. À la racine du dépôt, `Get-FileHash -LiteralPath 'exe/x2模拟器.exe' -Algorithm SHA256` permet de le comparer avec l’empreinte téléchargée. L’EXE peut aussi être lancé depuis un autre dossier.
3. Ouvrez l’EXE, attendez le panneau de travail, puis consultez l’état ou testez les actions dans le panneau de commandes.
4. Pour connecter l’agent d’exemple, exécutez depuis la racine du dépôt :

```powershell
python -m pip install -r example/x2_agent/requirements.txt
python example/x2_agent/demo.py
```

`state=online` confirme la connexion. La démo utilise du texte fixe et les fichiers audio fournis, sans service cloud. Pour les conversations réelles, configurez les clés à partir de `.env.example` selon le [guide Agent](../../example/x2_agent/docs/fr/README.md), arrêtez la démo puis lancez `python example/x2_agent/agent.py`. Fermez la fenêtre pour arrêter le simulateur ; Ctrl+C arrête l’agent.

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

Chaque caméra utilise les dimensions de la vue de scène pour cadrer le robot entier sans déformation. Le glissement orbital doit commencer dans cette vue ; la molette n’agit qu’à l’intérieur. Faire défiler un panneau latéral ne zoome pas la scène. Les vues de suivi conservent les repères du sol et une petite zone de mouvement libre. Dans les petites fenêtres, les deux panneaux défilent indépendamment.

## Modification et compilation

Consultez le [guide Unity](unity.md) pour modifier scènes, caméras, actions ou passerelle. Le mode Play utilise les mêmes raccourcis et commandes Agent. Fermez l’EXE portable avant de passer en mode Play pour éviter un conflit de port.

Unity Build produit un dossier complet contenant l’application et ses ressources. L’[outil d’empaquetage](../../tools/unity-packager/README.md) transforme ce dossier en un EXE unique.
