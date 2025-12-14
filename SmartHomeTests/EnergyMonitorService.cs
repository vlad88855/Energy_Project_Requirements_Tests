using Xunit;
using Moq;
using Energy_Project.Services;
using Energy_Project.Services.Interfaces;
using Energy_Project.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SmartHomeTests
{
    public class EnergyMonitorServiceTests
    {
        private readonly Mock<IDeviceRepository> _devices = new();
        private readonly Mock<IEnergyPlanRepository> _plans = new();
        private readonly Mock<INotificationService> _notify = new();
        private readonly Mock<IUsageLogRepository> _usageLog = new();

        private EnergyMonitorService CreateService()
            => new EnergyMonitorService(_devices.Object, _plans.Object, _notify.Object, _usageLog.Object);

        [Fact]
        public void Requirement01_ShouldCalculateConsumptionBasedOnActiveDevices()
        {
            // Arrange
            var devicesList = new List<Device>
            {
                new Device { Id = 1, PowerUsageWatts = 1000, IsOn = true },
                new Device { Id = 2, PowerUsageWatts = 500, IsOn = true },
                new Device { Id = 3, PowerUsageWatts = 2000, IsOn = false }
            };
            _devices.Setup(r => r.GetAll()).Returns(devicesList);

            var service = CreateService();

            // Act
            var result = service.CalculateCurrentUsageKwh();

            // Assert
            Assert.Equal(1.5, result);
        }

        [Fact]
        public void Requirement02_ShouldLogUsageForActiveDevices()
        {
            // Arrange
            var devicesList = new List<Device>
            {
                new Device { Id = 1, PowerUsageWatts = 1000, IsOn = true }
            };
            _devices.Setup(r => r.GetAll()).Returns(devicesList);

            var service = CreateService();

            // Act
            service.RecordUsageForInterval(2.0);

            // Assert
            _usageLog.Verify(x => x.LogDeviceUsage(1, 2000), Times.Once);
        }

        [Fact]
        public void Requirement03_ShouldAccumulateDailyUsage()
        {
            // Arrange
            var devicesList = new List<Device>
            {
                new Device { Id = 1, PowerUsageWatts = 1000, IsOn = true }
            };
            _devices.Setup(r => r.GetAll()).Returns(devicesList);

            var service = CreateService();

            // Act
            service.RecordUsageForInterval(1.0); // +1 kWh
            service.RecordUsageForInterval(1.0); // +1 kWh

            // Assert
            Assert.Equal(2.0, service.GetDailyUsage());
        }

        [Fact]
        public void Requirement04_P_ShouldSendAlertWhenOverloadDetected()
        {
            // Arrange
            _plans.Setup(p => p.GetCurrentPlan()).Returns(new EnergyPlan { DailyLimitKwh = 5.0 });

            var devicesList = new List<Device> { new Device { IsOn = true, PowerUsageWatts = 6000 } };
            _devices.Setup(r => r.GetAll()).Returns(devicesList);

            var service = CreateService();
            service.AlertsEnabled = true;

            // Act
            service.CheckForOverload();

            // Assert
            _notify.Verify(n => n.SendAlert(It.IsAny<string>()), Times.Once);
        }

        [Fact]
        public void Requirement04_N_ShouldNotSendAlertWhenDisabled()
        {
            // Arrange
            _plans.Setup(p => p.GetCurrentPlan()).Returns(new EnergyPlan { DailyLimitKwh = 5.0 });

            var devicesList = new List<Device> { new Device { IsOn = true, PowerUsageWatts = 6000 } };
            _devices.Setup(r => r.GetAll()).Returns(devicesList);

            var service = CreateService();
            service.AlertsEnabled = false;

            // Act
            service.CheckForOverload();

            // Assert
            _notify.Verify(n => n.SendAlert(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public void Requirement05_N_ShouldThrowIfNoPlanConfigured()
        {
            // Arrange
            _plans.Setup(p => p.GetCurrentPlan()).Returns((EnergyPlan)null);
            var service = CreateService();

            // Act & Assert
            Assert.Throws<InvalidOperationException>(() => service.CheckForOverload());
        }

        [Fact]
        public void Requirement05_P_ShouldCheckOverloadWhenPlanExists()
        {
            // Arrange
            _plans.Setup(p => p.GetCurrentPlan()).Returns(new EnergyPlan { DailyLimitKwh = 10.0 });
            var service = CreateService();

            // Act
            service.CheckForOverload();

            // Assert
            // no exception thrown
        }

        [Fact]
        public void Requirement06_ShouldSendAlertOnlyOncePerDay()
        {
            // Arrange
            _plans.Setup(p => p.GetCurrentPlan()).Returns(new EnergyPlan { DailyLimitKwh = 5.0 });
            var devicesList = new List<Device> { new Device { IsOn = true, PowerUsageWatts = 6000 } };
            _devices.Setup(r => r.GetAll()).Returns(devicesList);

            var service = CreateService();
            service.AlertsEnabled = true;

            // Act
            service.CheckForOverload(); // 1st
            service.CheckForOverload(); // 2nd

            // Assert
            _notify.Verify(n => n.SendAlert(It.IsAny<string>()), Times.Once);
        }

        [Fact]
        public void Requirement07_ShouldResetDailyUsage()
        {
            // Arrange
            var devicesList = new List<Device> { new Device { IsOn = true, PowerUsageWatts = 1000 } };
            _devices.Setup(r => r.GetAll()).Returns(devicesList);

            var service = CreateService();
            service.RecordUsageForInterval(5.0);

            // Act
            service.ResetDailyUsage();

            // Assert
            Assert.Equal(0.0, service.GetDailyUsage());
        }

        [Fact]
        public void Requirement08_P_ShouldUpdateLimitForValidValue()
        {
            // Arrange
            _plans.Setup(p => p.GetCurrentPlan()).Returns(new EnergyPlan { DailyLimitKwh = 100 });
            var service = CreateService();

            // Act
            service.UpdateEnergyLimit(500.0);

            // Assert
            _plans.Verify(p => p.UpdatePlan(It.IsAny<EnergyPlan>()), Times.Once);
        }

        [Fact]
        public void Requirement08_N_ShouldRejectInvalidLimit()
        {
            // Arrange
            var service = CreateService();

            // Act & Assert
            Assert.Throws<ArgumentOutOfRangeException>(() => service.UpdateEnergyLimit(1001.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => service.UpdateEnergyLimit(0.05));
        }

        [Fact]
        public void Requirement09_ShouldLogAndNotifyOnLimitUpdate()
        {
            // Arrange
            _plans.Setup(p => p.GetCurrentPlan()).Returns(new EnergyPlan { DailyLimitKwh = 100 });
            var service = CreateService();

            // Act
            service.UpdateEnergyLimit(200.0);

            // Assert
            _plans.Verify(p => p.RecordPlanChange(100, 200), Times.Once);
            _notify.Verify(n => n.SendAlert(It.Is<string>(s => s.Contains("updated"))), Times.Once);
        }

        [Fact]
        public void Requirement10_ShouldReturnCorrectDailyUsage()
        {
            // Arrange
            var devicesList = new List<Device> { new Device { IsOn = true, PowerUsageWatts = 1000 } };
            _devices.Setup(r => r.GetAll()).Returns(devicesList);

            var service = CreateService();
            service.RecordUsageForInterval(1.0);

            // Act
            var usage = service.GetDailyUsage();

            // Assert
            Assert.Equal(1.0, usage);
        }
    }
}