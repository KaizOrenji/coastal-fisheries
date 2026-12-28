# Coastal Fisheries 0.2.3 — audit d'équilibrage et fiabilité native Meitou 0.27.0

## Décision
Version de correction minimale, isolée de 0.2.2. Le FCS (20 records), les six recettes, les trois durées, les quotas, les textures et les maillages sont inchangés. Meitou 0.27.0 ; candidat manifeste API 2, =0.27.0. Aucun lancement du client graphique, jeu ou sauvegarde de joueur, aucune installation, aucun dépôt ni Workshop.

## Régressions reproduites sur 0.2.2 et corrigées dans 0.2.3
| Cas natif synthétique | Avant | Après |
|---|---|---|
| Rive étroite : +X et secours +Z immergés | Filet posé à (6,105,1) sur fond 80 (flottant) | Position (2,105,0), sol 105 ; vérification terrain, acidité, navmesh, accessibilité et intérieur ; refuse si aucun emplacement stable |
| Prop retiré puis remplacé par un exemplaire identique | 2 poissons accordés malgré disparition de l'identité originale | 0 poisson ; identité native stricte tant que le monde est actif ; nettoyage du doublon |
| Deux nasses dans la même cellule de sauvegarde | Acceptées | Rejet et préservation des octets |
| Horodatage stock postérieur au watermark de sauvegarde | Accepté | Rejet et préservation des octets |
| Rive sèche acide et eau neutre | Canne utilisable | Refus sans récolte ni appât consommé |

Contrôles supplémentaires : inventaire natif réduit réellement plein, aucun poisson/appât/quota/stock consommé ; recharge native avec deux props à la même position, aucune capture et nettoyage des orphelins ; prix de revente neutre des deux props temporaires = zéro. La réassociation par position ne s'applique qu'à une sauvegarde rechargée et à un seul exemplaire correspondant ; un runtime actif n'adopte pas un autre identifiant.

Le schéma interne V2 reste inchangé pour les sauvegardes cohérentes. Les doublons/horodatages impossibles/position hors portée de la cellule/écart anormal du marqueur/durée incohérente sont refusés en préservant les octets et bloquant la pêche/nettoyage jusqu'à réparation. L'original de sauvegarde synthétique valide est relu à l'identique.

## Economie : mesure native 0.27, marché neutre
L'ancien tableau FCS 600 cats pour poissons signifie valeur du record, pas prix de vente. Le moteur crée les items de récolte avec charges à 50 % (qualité 0), et applique la catégorie et prix de butin. Appel réel Market.UnitPrice sur les items natifs, Trader.None, faction joueur, sans culture/marge de ville. **Thinfish / Grand Fish : 360 cats à l'achat ; 180 cats à la vente**. Nutrition native normalisée 0,10 / 0,15, masses 1 kg. Dried Fish vanilla : nutrition 0,20 ; vente 180. Foul meat appât : vente 0 / achat 1. Les marchés régionaux, l'état du poisson, les négociants et le temps de déplacement réels peuvent modifier ces chiffres.

| Equipement | Coût neutre des ingrédients | Vente neutre du produit | Temps / rôle |
|---|---:|---:|---|
| Canne | tissu 63 + fer 135 = 198 | 218 | 1,5 h, un poisson, appât consommé seulement si capture |
| Filet | 4×63 + cuir 156 = 408 | 449 | 2,5 h, jusqu'à 2, possible Grand Fish en eau profonde, sans appât |
| Nasse | 2×63 + cuir 156 + fer 135 = 417 | 460 | 6 h passive, 1 poisson, collecte manuelle ; expire après 24 h |

La marge des équipements avoisine 10 %, issue de la formulation native : ce n'est pas une boucle de gain infini, matériaux et fabrication requis. L'achat éventuel de matériaux subit les prix locaux. La canne est moins coûteuse, filet plus cher mais sans appât, nasse passive plus chère et plus lente. Le joueur peut travailler à autre chose entre pose et relève, mais ne peut pas commencer une autre session de pêche avec la même recrue.

| Recette | Valeur de vente ingrédients (neutre) | Vente du plat | Différence | Nutrition native | Masse kg |
|---|---:|---:|---:|---:|---:|
| Saltless Dried Strips | 360 | 396 | +36 | 0,20 | 1 |
| Brackish Root Broth | 235 | 228 | -7 | 0,14 | 1,3 |
| Shorekeeper Meal | 235 | 228 | -7 | 0,19 | 1,6 |
| Marsh Rice Fish Bowl | 257 | 240 | -17 | 0,22 | 1,6 |
| Green Shore Bowl | 295 | 261 | -34 | 0,21 | 1,6 |
| Coastal Field Ration | 937 | 951 | +14 | 0,425 | 1,4 |

Le séchage conserve la nutrition de deux poissons et réduit la masse de 2 à 1 kg. Les plats régionaux combinent pêche et ressources locales. La ration de terrain a une légère prime de fabrication et compacité ; toutes les recettes consomment des ingrédients. La marge de transformation des six recettes reste contenue. Valeurs mesurées pour des items synthétiques fraîchement créés ; une chaîne de production complète avec ouvriers n'a pas été simulée. Aucune modification du FCS, pas de nerf arbitraire.

## Cadence : ledger réel, 72 heures synthétiques
Test-Cadence.ps1 : pas de trajet/sommeil/combat, vérification à 15 minutes, inventaire disponible, collecte/reprise à l'échéance ; scénario volontairement favorable, pas un débit mesuré d'une partie.

| Scénario | J1 | J2 | J3 | Total | Vente neutre brute totale |
|---|---:|---:|---:|---:|---:|---:|
| Canne seule, cellule fixe | 9 | 4 | 5 | 18 | 3 240 |
| Filet seul, cellule fixe | 8 | 5 | 5 | 18 | 3 240 |
| Nasse seule, cellule fixe | 3 | 4 | 4 | 11 | 1 980 |
| Trois recrues, même cellule | 9 | 4 | 5 | 18 | 3 240 |
| Trois recrues, cellules séparées | 10 | 10 | 10 | 30 | 5 400 |

Ressource locale de cinq poissons, régénération un toutes les cinq heures ; même cellule ne gagne pas un stock dupliqué. Le plafond de dix poissons/jour/mondial correspond à **1 800 cats de vente neutre brute** (pas 6 000). La simple multiplication des recrues/lieux ne supprime pas le plafond. La cadence après premier jour devient modeste, cinq poissons environ par cellule/jour. Le filet peut rapporter plus de nutrition avec un poisson grand et n'utilise aucun appât ; la nasse passive économise du temps actif. Aucune raison de modifier les durées, stocks ou prix avant une partie jetable réelle.

## Tests et limites
- 17/17 checks natifs existants 0.27 + 9/9 extensions = **26/26** checks, mode headless géré. Deux builds propres, aucune erreur ni avertissement ; code de sortie non nul en cas de régression supplémentaire.
- 29/29 assertions autonomes du ledger ; 5 scénarios cadence passés.
- Build/native-before-economy.txt, Build/native-final.txt, Build/ledger-after.txt, Build/cadence.json : preuves avant/après locales.
- Test graphique réel, relief complexe/obstacles et comportement du personnage, accès de l'IA et animations propres, fabrication par un ouvrier et rendu du matériau in-game restent à faire. La simulation de berge échantillonne l'altitude réelle et météo, mais ne garantit pas une connexion hydrologique ou le tracé du chemin. Pas d'affirmation de compatibilité Workshop ou de publication.

