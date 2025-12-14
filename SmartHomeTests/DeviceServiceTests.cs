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
    public class DeviceServiceTests
    {
        private readonly Mock<IDeviceRepository> _repo = new();

        private DeviceService CreateService() => new DeviceService(_repo.Object);

        [Fact]
        public void Requirement11_P_ShouldTurnOnDeviceWithinPowerLimit()
        {
            // Arrange
            var device = new Device { Id = 1, PowerUsageWatts = 2000, IsOn = false };
            _repo.Setup(r => r.GetById(1)).Returns(device);

            var service = CreateService();

            // Act
            bool result = service.ToggleDevice(1, true);

            // Assert
            Assert.True(result);
            Assert.True(device.IsOn);
        }

        [Fact]
        public void Requirement11_N_ShouldPreventTurningOnHighPowerDevice()
        {
            // Arrange
            var device = new Device { Id = 1, PowerUsageWatts = 3500, IsOn = false };
            _repo.Setup(r => r.GetById(1)).Returns(device);

            var service = CreateService();

            // Act & Assert
            Assert.Throws<InvalidOperationException>(() => service.ToggleDevice(1, true));
        }

        [Fact]
        public void Requirement12_ShouldUpdateLastToggledTime()
        {
            // Arrange
            var device = new Device { Id = 1, PowerUsageWatts = 100, IsOn = false };
            _repo.Setup(r => r.GetById(1)).Returns(device);
            var before = DateTime.UtcNow;

            var service = CreateService();

            // Act
            service.ToggleDevice(1, true);

            // Assert
            Assert.True(device.LastToggledAt >= before);
        }

        [Fact]
        public void Requirement13_ShouldUpdateDeviceInRepository()
        {
            // Arrange
            var device = new Device { Id = 1, PowerUsageWatts = 100, IsOn = false };
            _repo.Setup(r => r.GetById(1)).Returns(device);

            var service = CreateService();

            // Act
            service.ToggleDevice(1, true);

            // Assert
            _repo.Verify(r => r.Update(device), Times.Once);
        }

        [Fact]
        public void Requirement14_P_ShouldToggleExistingDevice()
        {
            // Arrange
            var device = new Device { Id = 1, IsOn = false };
            _repo.Setup(r => r.GetById(1)).Returns(device);

            var service = CreateService();

            // Act
            service.ToggleDevice(1, true);

            // Assert
            Assert.True(device.IsOn);
        }

        [Fact]
        public void Requirement14_N_ShouldThrowForNonExistentDevice()
        {
            // Arrange
            _repo.Setup(r => r.GetById(999)).Returns((Device)null);

            var service = CreateService();

            // Act & Assert
            Assert.Throws<ArgumentException>(() => service.ToggleDevice(999, true));
        }

        [Fact]
        public void Requirement15_ShouldReturnActiveDevicesCount()
        {
            // Arrange
            var devicesList = new List<Device>
            {
                new Device { Id = 1, IsOn = true },
                new Device { Id = 2, IsOn = true },
                new Device { Id = 3, IsOn = false }
            };
            _repo.Setup(r => r.GetAll()).Returns(devicesList);

            var service = CreateService();

            // Act
            var count = service.GetActiveDeviceCount();

            // Assert
            Assert.Equal(2, count);
        }
    }
}