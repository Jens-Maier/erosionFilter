// https://gist.github.com/rodrigoueda/934dd869779e12a5d90fe2be926c5285


// --- Erosion Utility Functions ---

float smooth_start(float t, float smoothing)
{
    if (smoothing <= 0.0001) return t; 
    if (t >= smoothing) return t - 0.5 * smoothing;
    return 0.5 * t * t / smoothing;
}

float ease_out(float t)
{
    // Flip by subtracting from one. saturate is HLSL's clamp01
    float v = 1.0 - saturate(t);
    // Raise to a power of two and flip back.
    return 1.0 - v * v;
}

float pow_inv(float t, float power)
{
    return 1.0 - pow(1.0 - saturate(t), power);
}


void voronoiErosionFilter_float(float2 uvCoordinates, float2 slopeUV, float angleOffset, float cellDensity, float stripeFrequency, float octaves, float lacunarity, float gain, float fadeTargetIn, float gullyWeight, out float3 voronoiResult, out float2 stripes, out float2 stripeSlope, out float2 slope, out float fadeTargetOut)
{
    // mask parameters
    float onset = 1.25;
    float roundingForInput = 0.1;
    float detail = 1.5;

    // initial steepness
    float slopeLength = max(length(slopeUV), 0.0001);

    // initialise combiMask
    float combiMask = 0.0;
    combiMask = ease_out(smooth_start(slopeLength * onset, roundingForInput * onset));



    float2 cellIndex = float2(floor(uvCoordinates.x * cellDensity), floor(uvCoordinates.y * cellDensity));
    float2 fractionalUV = frac(uvCoordinates * cellDensity);

    // first pass: regular voronoi
    float2 closestGridPoint, cellLocalUV;
    float minimumDistance = 8.0;

    // erosion noise
    

    int oct = (int)octaves;

    float totalHeight =  0.0;
    float2 slopeUVaccumulated = slopeUV;
    float stripeFrequencyOctave = stripeFrequency;
    float strength = 1.0;

    for (int octave = 0; octave < oct; octave++)
    {
        float weightSum = 0.0;

        float2 phaseDir = float2(0.0, 0.0);

        // // Get a vector orthogonal to the input direction, with a
        // magnitude proportional to the frequency of the stripes.
        float2 normalisedSlope = normalize(slopeUVaccumulated);
        float2 sideDir = normalisedSlope.yx * float2(-1.0, 1.0);


        for (int yOffset = -1; yOffset <= 2; yOffset++)
        {
            for (int xOffset = -1; xOffset <= 2; xOffset++)
            {
                float2 gridOffset = float2(xOffset, yOffset);

                // voronoi noise
                float2x2 randomMatrix = float2x2(15.27, 47.63, 99.41, 89.98);
                float2 randomUV = frac(sin(mul(gridOffset + cellIndex, randomMatrix)) * 46839.32);
                float2 cellOriginOffset = float2(sin(randomUV.y * angleOffset) * 0.5 + 0.5, cos(randomUV.x * angleOffset) * 0.5 + 0.5);

                float2 relativePosition = gridOffset + cellOriginOffset - fractionalUV;
                float distanceSquared = dot(relativePosition, relativePosition);

                if (distanceSquared < minimumDistance) {
                    minimumDistance = distanceSquared;
                    cellLocalUV = relativePosition;
                    closestGridPoint = gridOffset;
                }

                // erosion noise
                float weight = exp(-distanceSquared * 2.0);
                weight = max(0.0, weight - 0.01111);
                // The waveInput is a gradient which increases in value along sideDir. Its rate of
                // change is the freq times tau, due to the multiplier pre-applied to sideDir.
                float waveInput = dot(relativePosition, sideDir) * stripeFrequencyOctave;

                // Add this cell's cosine and sine wave contributions to the interpolated value.
                phaseDir += float2(cos(waveInput), sin(waveInput)) * weight;
                weightSum += weight;

            }
        }

        //float phase = (cellLocalUV.x * cos(angleOffset * cellIndex.x) + cellLocalUV.y * sin(angleOffset * cellIndex.y)) * stripeFrequency;
        float2 interpolatedPhase = phaseDir / max(weightSum, 0.001); // (cos, sin)

        // amplitude of combined waves
        float magnitude = sqrt(dot(interpolatedPhase, interpolatedPhase));

        // normalise magnitude
        float normalisationThreshold = 0.5;
        magnitude = max(1.0 - normalisationThreshold, magnitude);

        // --- blending phase ---

        stripes = interpolatedPhase / magnitude;

        float rawGullyHeight = stripes.x;
        float2 rawGullySlope = -stripes.y * sideDir * stripeFrequencyOctave;

        // blend gully with fadeTarget
        float fadedGullyHeight = lerp(fadeTargetIn, rawGullyHeight * gullyWeight, combiMask);
        float2 fadedGullySlope = lerp(float2(0.0, 0.0), rawGullySlope * gullyWeight, combiMask);

        totalHeight += fadedGullyHeight * strength;
    
        //float2 gullyStripeSlope = rawGullySlope * strength; // d/dx(cos(f*x) = -sin(f*x) * f

        stripeSlope = fadedGullySlope * strength;

        slopeUVaccumulated += fadedGullySlope * strength;

        // update fadeTarget for next octave:
        fadeTargetOut = fadedGullyHeight;

        float newMask = ease_out(smooth_start(abs(stripes.y) * onset, roundingForInput * onset));

        combiMask = pow_inv(combiMask, detail) * newMask;

        //slope = sin((cellLocalUV.x * cos(angleOffset * cellIndex.x) + cellLocalUV.y * sin(angleOffset * cellIndex.y)) * stripeFrequency);

        stripeFrequencyOctave *= lacunarity;
        strength *= gain;

    }
    
    stripes = float2(totalHeight, 0.0);
    stripeSlope = slopeUVaccumulated - slopeUV; // return just the added erosion slope
    slope = slopeUVaccumulated;
    
    //float slopeSquared = slopeUV.x * cellLocalUV.x + slopeUV.y * cellLocalUV.y;
    
    //float waveInput = dot(cellLocalUV, sideDir) * stripeFrequency;
    
    //float weight = exp(-(cellLocalUV.x * cellLocalUV.x + cellLocalUV.y * cellLocalUV.y) * 2.0);
    //weight = max(0.0, weight - 0.01111);
    
    //stripes = float2(cos(waveInput * 3.0), sin(waveInput * 3.0));




    //        float weight = exp(-sqrDist * 2.0);
    //        weight = max(0.0, weight - 0.01111);
    //        weightSum += weight;
    //        float waveInput = dot(vectorFromCellPoint, sideDir) + offset;
    //        phaseDir += vec2(cos(waveInput), sin(waveInput)) * weight;


    // voronoi: second pass: distance to borders
    minimumDistance = 8.0;
    for (int yOffset = -2; yOffset <= 2; yOffset++) {
        for (int xOffset = -2; xOffset <= 2; xOffset++) {
            float2 gridOffset = closestGridPoint + float2(xOffset, yOffset);
            float2x2 randomMatrix = float2x2(15.27, 47.63, 99.41, 89.98);
            float2 randomUV = frac(sin(mul(gridOffset + cellIndex, randomMatrix)) * 46839.32);
            float2 cellOriginOffset = float2(sin(randomUV.y * angleOffset) * 0.5 + 0.5, cos(randomUV.x * angleOffset) * 0.5 + 0.5);

            float2 relativePosition = gridOffset + cellOriginOffset - fractionalUV;

            if (dot(cellLocalUV - relativePosition, cellLocalUV - relativePosition) > 0.0001) {
                minimumDistance = min(minimumDistance, dot(0.5 * (cellLocalUV + relativePosition), normalize(relativePosition - cellLocalUV)));
            }
        }
    }
    voronoiResult = float3(cellLocalUV.x, cellLocalUV.y, minimumDistance);
}