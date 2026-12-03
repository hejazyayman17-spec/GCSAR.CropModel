# Getting Started with GCSAR Crop Model

## Quick Start

### Installation

1. **Clone the repository**
   ```bash
   git clone https://github.com/YourUsername/GCSAR.CropModel.git
   cd GCSAR.CropModel
   ```

2. **Build the project**
   ```bash
   dotnet build GCSAR.CropModel.sln
   ```

3. **Run the UI application**
   ```bash
   dotnet run --project GCSAR.CropModel.UI/GCSAR.CropModel.UI.csproj
   ```

## Project Overview

GCSAR Crop Model is a comprehensive crop simulation system designed for:
- **Crop Growth Simulation** - Accurate modeling of plant development
- **Water Management** - Soil water balance and irrigation scheduling
- **Nitrogen Management** - Balance calculations and application timing
- **Climate Scenarios** - Future climate impact assessment
- **Stress Modeling** - Thermal and other stress effects on yield

## Key Features

### Core Simulation Engine
- Daily time-step crop growth simulation
- Modular architecture for easy customization
- Support for multiple crop types and varieties
- Extensive parameter database

### Modules

**Growth & Development**
- Phenological stage tracking
- Vernalization requirements
- Thermal time accumulation

**Water Management**
- Reference evapotranspiration (Penman-Monteith)
- Soil water balance
- Irrigation scheduling
- Water stress effects

**Nitrogen Management**
- Nitrogen balance calculations
- Demand-based scheduling
- Nitrogen stress effects on growth

**Weather & Climate**
- Daily weather data input
- Climate scenario generation
- Historical weather support

## Using the Application

### Preparing Input Data

Create input files with the following structure:

**Weather Data (CSV)**
```csv
Date,Tmin,Tmax,Prec,Rad,RH,Wind
2024-01-01,5.2,15.8,0.0,12.5,65.0,2.1
```

**Crop Parameters**
- Use the UI to load cultivar database
- Adjust crop-specific parameters
- Configure soil and site properties

### Running Simulations

1. Load weather data
2. Select crop and cultivar
3. Define management events (irrigation, fertilizer, etc.)
4. Run simulation
5. Export results

## Configuration Files

The application supports JSON configuration for:
- Crop parameters
- Soil profiles
- Site locations
- Simulation settings

See `RESEARCHER_GUIDE.md` for detailed configuration examples.

## Understanding the Output

Simulation results include:
- **Daily State Data** - Growth stage, biomass, LAI, etc.
- **Water Balance** - Soil water, ET, stress indices
- **Nitrogen Balance** - N uptake, soil N, stress effects
- **Yield Estimation** - Final biomass and grain yield

## Module Architecture

### Core Module
- Interfaces and base classes
- Data models and structures
- Database operations

### Engine Module
- Simulation engine
- Individual calculation modules
- Calibration tools

### UI Module
- Windows Forms application
- Data visualization
- Results export

### Sandbox
- Testing and experimentation
- Sensitivity analysis
- Validation tools

## Common Tasks

### Running Sensitivity Analysis
```bash
dotnet run --project GCSAR.CropModel.Sandbox/GCSAR.CropModel.Sandbox.csproj -- sensitivity
```

### Exporting Daily Results
The UI provides export functionality for:
- CSV export of daily simulation state
- JSON export for data interchange
- Comparison charts and reports

### Calibrating Phenology
Use the `PhenologyCalibrator` to match simulated dates with observed field data.

## Troubleshooting

### Build Issues
- Ensure .NET 6.0+ is installed
- Check all NuGet packages are restored: `dotnet restore`
- Verify Visual Studio has latest updates

### Runtime Errors
- Check input data format and completeness
- Verify parameter values are within reasonable ranges
- Review error logs for detailed messages

### Performance
- For large-scale simulations, use the Sandbox application
- Consider parallel runs for sensitivity analysis
- Use climate scenarios for future projections

## Next Steps

1. Review `RESEARCHER_GUIDE.md` for advanced configuration
2. Check `CALIBRATION_GUIDE.md` for model calibration
3. Explore the `Phase1Harness` for validation examples
4. Run sample simulations with provided data

## Support & Documentation

- **README.md** - Comprehensive project overview
- **NITROGEN_MODEL_DOCUMENTATION.md** - Nitrogen module details
- **RESEARCHER_GUIDE.md** - Research and analysis guide
- **CONTRIBUTING.md** - Development guidelines

## Contributing

We welcome contributions! Please see `CONTRIBUTING.md` for guidelines.

## License

This project is licensed under the MIT License - see `LICENSE` file for details.

---

**Happy modeling!**
