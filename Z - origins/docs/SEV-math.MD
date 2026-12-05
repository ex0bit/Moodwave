# Moodwave Analytical Engine: Continuous SEV Specification

This document defines the mathematical architecture for computing **Scrobble Emotional Variability (SEV)** in real-time. By transitioning from batch-processed time-interval calculations to an **Exponentially Weighted Moving Average (EWMA)** model with half-life decay, the system computes macro-psychological states continuously without parsing historical databases, minimizing battery and CPU overhead.

---

## I. Coordinate Mapping & Spatial Normalization

Let each incoming track be classified by a 3-bit binary vector $[V, E, T]$ representing Valence, Energy, and Texture. To honor the polar axis alignment where $000$ represents the absolute Inward Pole and $111$ represents the absolute Outward Pole, the bits are mapped to a 3D unit sphere centered at the origin.

1. **Initial Centering:**
   $$x_0 = V - 0.5, \quad y_0 = E - 0.5, \quad z_0 = T - 0.5$$

2. **Vector Normalization:**
   The raw centered vector is projected onto the surface of a unit sphere:
   $$\vec{v} = \frac{[x_0, y_0, z_0]}{\sqrt{x_0^2 + y_0^2 + z_0^2}}$$

3. **Polar Realignment (Rotation Matrix):**
   To orient the main diagonal along the vertical $Z$-axis (such that $111 \to [0, 0, 1]$ and $000 \to [0, 0, -1]$), vector $\vec{v}$ is multiplied by a fixed orthogonal rotation matrix $R$:
   $$\vec{u} = R \cdot \vec{v}$$
   Where $\vec{u} = [x, y, z]$ constitutes the final normalized coordinate vector utilized in all subsequent downstream math.

---

## II. The Continuous Streaming Update Engine

Instead of tracking rigid chronological buckets, the system maintains three concurrent time horizons managed via exponential time-decay half-lives ($\tau$).

### 1. Configuration Constants
| Timeframe Horizon | Target Window | Half-Life ($\tau$) | Clinical Significance |
| :--- | :--- | :--- | :--- |
| **Short-Term** | 3 Days | 1.5 Days | Acute situational vibe / current focus state |
| **Medium-Term** | 2 Weeks | 7.0 Days | Acute affective state / clinical pivot baseline |
| **Long-Term** | 3 Months | 45.0 Days | Core personality baseline / psychological trait |

### 2. Time-Decay Coefficient ($\alpha$)
When a new scrobble arrives, the system calculates the time delta ($\Delta t$) in days since the last update for that specific horizon. The decay factor $\alpha$ determines how much past memory is retained:
$$\alpha = e^{-\frac{\Delta t}{\tau}}$$

### 3. Iterative Coordinate Centroid Update
Rather than re-averaging history, the running centroid vector $\vec{C}$ for a given time horizon is updated instantly using the cached state $\vec{C}_{\text{cached}}$ and the new track vector $\vec{u}_{\text{new}}$:
$$\vec{C}_{\text{raw}} = (\alpha \cdot \vec{C}_{\text{cached}}) + ((1 - \alpha) \cdot \vec{u}_{\text{new}})$$

$$\vec{C}_{\text{updated}} = \frac{\vec{C}_{\text{raw}}}{||\vec{C}_{\text{raw}}||}$$

---

## III. Streaming Scrobble Emotional Variability (SEV)

True emotional distance on a sphere is measured via angular velocity rather than flat Euclidean metrics. 

### 1. Immediate Angular Velocity ($\theta_{\text{new}}$)
The angular jump between the immediately preceding track vector ($\vec{u}_{\text{old}}$) and the incoming track vector ($\vec{u}_{\text{new}}$) is calculated via their dot product:
$$\theta_{\text{new}} = \arccos(\vec{u}_{\text{old}} \cdot \vec{u}_{\text{new}}) \quad \in [0, \pi] \text{ radians}$$

### 2. Streaming Variance Math (Welford's Modified EWMA)
To avoid multi-pass loops over history, the running mean angular step ($\bar{\theta}$) and the running emotional variance ($\text{Var}_{\theta}$) are tracked iteratively using the calculated time-decay factor $\alpha$:

$$\text{Step Delta} = \theta_{\text{new}} - \bar{\theta}_{\text{cached}}$$

$$\bar{\theta}_{\text{updated}} = \bar{\theta}_{\text{cached}} + (1 - \alpha) \cdot \text{Step Delta}$$

$$\text{Var}_{\theta, \text{updated}} = \alpha \cdot \left( \text{Var}_{\theta, \text{cached}} + (1 - \alpha) \cdot \text{Step Delta}^2 \right)$$

---

## IV. The Continuous Density Dampener

To prevent a small number of scattered scrobbles from skewing the short-term or medium-term indicators, a Continuous Scrobble Counter ($N_c$) tracks volume density without row-counting.

1. **Streaming Count Update:**
   $$N_{c, \text{updated}} = (N_{c, \text{cached}} \cdot \alpha) + 1$$

2. **Dampening Scaler:**
   The raw variance is subjected to an asymptotic dampening function, where $\kappa$ represents the system sensitivity calibration constant:
   $$\text{SEV}_{\text{final}} = \text{Var}_{\theta, \text{updated}} \times \left( 1 - e^{-\kappa N_{c, \text{updated}}} \right)$$

---

## V. Cross-Horizon Baselines & State Interpretation

To accurately evaluate the Medium-Term state, its metrics are cross-referenced directly against the Long-Term macro-control baseline to output real-time visual instructions for the visualizer's $X$-axis telemetry.

### 1. The SEV Deviation Ratio (Rigidity Tracking)
Determines if the user's emotional volatility is compressing or expanding relative to their long-term trait:
$$\Delta\text{SEV} = \frac{\text{SEV}_{\text{2w}}}{\text{SEV}_{\text{3m}}}$$

### 2. The Centroid Distance Delta (Fractionation Tracking)
Calculates the spatial distance between the 2-week active center of gravity and the 3-month anchor baseline:
$$\Omega = \arccos(\vec{C}_{\text{2w}} \cdot \vec{C}_{\text{3m}})$$

### 3. Visual Telemetry Matrix
The analytical engine passes these two metrics to the UI to render the geometric structure of the continuous ribbon or the layout of the splash export:

| Condition | Threshold Criteria | Telemetry Action | Clinical Fingerprint |
| :--- | :--- | :--- | :--- |
| **Equilibrium** | $\Delta\text{SEV} \approx 1.0$ <br> $\Omega \le \text{SEV}_{\text{3m}}$ | **Sinusoidal Oscillation**<br>Natural, rhythmic left-to-right fluid sway. | **Psychological Flexibility**<br>Healthy, active emotional metabolism. |
| **Stagnation** | $\Delta\text{SEV} \to 0$ <br> $\Omega \le \text{SEV}_{\text{3m}}$ | **Linear Rigidity**<br>Ribbon collapses into a frozen, straight flatline. | **Emotional Immobilization**<br>Anhedonia, burnout, or depressive flattening. |
| **Dissonance** | $\Delta\text{SEV} > \text{Normal}$ <br> $\Omega \gg \text{SEV}_{\text{3m}}$ | **Fractionation / Splitting**<br>The river ruptures into isolated, parallel streams. | **Affective Incongruence**<br>Compartmentalized coping or severe mental friction. |