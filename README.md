# OTT Moonrise

OTT Moonrise é um protótipo de ação e plataforma 2D com três classes jogáveis. O checkpoint **v0.4.3** usa C#, Unity 6.3 LTS (`6000.3.29f1`), URP 2D e Unity Input System.

## Como abrir

1. Instale ou selecione a Unity `6000.3.29f1` no Unity Hub.
2. Use **Add** no Unity Hub e selecione a pasta que contém `Assets`, `Packages` e `ProjectSettings`.
3. Na primeira abertura, aguarde a resolução de pacotes e a importação dos assets.
4. Abra `Assets/Scenes/ClassSelection.unity`, entre em **Play Mode**, escolha a classe e entre na arena.

`MovementTest` e `CombatTest` são cenas de teste para movimentação e combate. O estande no lado direito de `ClassArena` tem alvos em três alturas, plataformas One-Way e um anteparo para testar tiros bloqueados.

## Classes

| Classe | Ataque básico | Q | E | R |
|---|---|---|---|---|
| Assassino | Combo de foice com quatro golpes | Corte Sombrio | Dança da Foice | Eclipse Fatal |
| Arqueiro | Flecha direcionável em 360° | Flecha Perfurante | Chuva de Flechas | Flecha Lunar |
| Mago | Centelha direcionável em 360° | Meteoro Arcano | Prisão Elemental | Explosão Astral |

## Controles

| Ação | Windows | Controles na tela |
|---|---|---|
| Mover | **A/D** ou **←/→** | Joystick esquerdo |
| Correr | **Shift** | — |
| Pular | **Espaço** | **Pulo** |
| Esquivar | **J** | **Dash** |
| Ataque básico | Botão esquerdo do mouse | **Ataque** |
| Habilidades | **Q**, **E**, **R** | Três botões de habilidade |
| Cancelar uma mira | **Esc** | Nas habilidades de área, arraste até a região vermelha e solte |

Com Arqueiro ou Mago, um clique ou toque breve dispara horizontalmente ao soltar. Segure para ver a seta de mira, aponte com o cursor no Windows ou arraste a partir do ponto inicial do toque e solte para disparar uma vez. No toque, o joystick e o pulo podem ser usados com outros dedos durante a mira.

Para habilidades com área selecionável, segure o comando, posicione a área e solte para confirmar. Cancelar a mira antes de confirmar preserva a recarga da habilidade.

## Mecânicas e testes

- Movimentação lateral com aceleração, corrida, pulo variável, Coyote Time e Jump Buffer.
- Wall Slide, Wall Jump direcional e Double Dash com invulnerabilidade e recarga conjunta das duas cargas.
- Combos corpo a corpo, habilidades de área, mira direcional, projéteis básicos que atravessam plataformas One-Way e HUD de vida e recarga.
- O checkpoint v0.4.3 teve **95 testes Play Mode aprovados** no Editor. Para executar a suíte, abra **Window → General → Test Runner**, selecione **PlayMode** e clique em **Run All**.

O repositório guarda `Assets` com seus `.meta`, `Packages` e `ProjectSettings`. A Unity recria os caches e os arquivos gerados localmente ao abrir o projeto.
